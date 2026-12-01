using JoJoStands.Items.CraftingMaterials;
using JoJoStands.Networking;
using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.NPCs.Critters
{
    public class GreenBabyNPC : ModNPC
    {
        public override string Texture => Mod.Name + "/Items/CraftingMaterials/GreenBaby";

        private const float WalkSpeed = 0.8f;
        private const float JumpSpeed = 5f;
        private const int MaxWanderTiles = 25;
        private const float AvoidDistance = 4f * 16f;

        public static uint LastAliveTick;

        private int Owner => (int)NPC.ai[0];
        private ref float DecisionTimer => ref NPC.ai[1];
        private ref float Walking => ref NPC.ai[2];
        private float HomeTileX => NPC.ai[3];

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
            Main.npcCatchable[Type] = true;
            NPCID.Sets.CountsAsCritter[Type] = true;
            NPCID.Sets.ImmuneToAllBuffs[Type] = true;
            NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers() { Hide = true });
        }

        public override void SetDefaults()
        {
            NPC.width = 32;
            NPC.height = 46;
            NPC.lifeMax = 5;
            NPC.friendly = true;
            NPC.dontTakeDamage = true;
            NPC.immortal = true;
            NPC.lavaImmune = true;
            NPC.netAlways = true;
            NPC.knockBackResist = 0f;
            NPC.aiStyle = -1;
            NPC.catchItem = ModContent.ItemType<GreenBaby>();
            NPC.HitSound = SoundID.NPCHit1;
        }

        public override bool CheckActive()
        {
            return false;
        }

        public override void AI()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && !Main.player[Owner].active)
            {
                NPC.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
                return;
            }

            LastAliveTick = Main.GameUpdateCount;
            Wander();
            SlowApproachingThings();
            Lighting.AddLight(NPC.Center, 0.15f, 0.45f, 0.2f);
            if (!Main.dedServ && Main.rand.NextBool(6))
            {
                int dustIndex = Dust.NewDust(NPC.position - new Vector2(8f), NPC.width + 16, NPC.height + 16, DustID.GreenFairy, Scale: 0.8f);
                Main.dust[dustIndex].noGravity = true;
                Main.dust[dustIndex].velocity *= 0.3f;
            }
        }

        private void Wander()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                DecisionTimer--;
                if (DecisionTimer <= 0f)
                {
                    DecisionTimer = Main.rand.Next(2 * 60, 5 * 60);
                    Walking = Main.rand.NextBool() ? 1f : 0f;
                    NPC.direction = Main.rand.NextBool() ? 1 : -1;
                    NPC.netUpdate = true;
                }

                float tilesFromHome = NPC.Center.X / 16f - HomeTileX;
                if (Math.Abs(tilesFromHome) > MaxWanderTiles && Math.Sign(tilesFromHome) == NPC.direction)
                {
                    NPC.direction = -NPC.direction;
                    Walking = 1f;
                    NPC.netUpdate = true;
                }
            }

            if (Walking == 1f && SomeoneNearby(NPC.direction))
            {
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    if (SomeoneNearby(-NPC.direction))
                        Walking = 0f;
                    else
                        NPC.direction = -NPC.direction;
                    NPC.netUpdate = true;
                }
                else
                {
                    NPC.velocity.X = 0f;
                    return;
                }
            }

            bool onGround = NPC.velocity.Y == 0f;
            if (Walking == 1f)
            {
                NPC.velocity.X = NPC.direction * WalkSpeed;
                if (NPC.collideX)
                {
                    if (onGround)
                        NPC.velocity.Y = -JumpSpeed;
                    else if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        NPC.direction = -NPC.direction;
                        NPC.netUpdate = true;
                    }
                }
            }
            else
            {
                NPC.velocity.X *= 0.8f;
            }
        }

        private void SlowApproachingThings()
        {
            const float radiusSQ = GreenGreenGrassOfHomePlayer.EffectRadius * GreenGreenGrassOfHomePlayer.EffectRadius;
            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC other = Main.npc[n];
                if (other.active && other.type != Type && other.DistanceSQ(NPC.Center) <= radiusSQ)
                    other.velocity = SlowApproach(other.Center, other.velocity);
            }

            for (int p = 0; p < Main.maxProjectiles; p++)
            {
                Projectile proj = Main.projectile[p];
                if (!proj.active || proj.DistanceSQ(NPC.Center) > radiusSQ || proj.minion || Main.projPet[proj.type])
                    continue;
                if (proj.owner < Main.maxPlayers && proj.friendly && GreenGreenGrassOfHomePlayer.HasWhitesnakeOut(Main.player[proj.owner]))
                    continue;

                proj.velocity = SlowApproach(proj.Center, proj.velocity);
            }
        }

        private Vector2 SlowApproach(Vector2 position, Vector2 velocity)
        {
            Vector2 toBaby = NPC.Center - position;
            if (Vector2.Dot(velocity, toBaby) <= 0f)
                return velocity;

            float distance = toBaby.Length();
            if (distance == 0f)
                return velocity;

            Vector2 direction = toBaby / distance;
            float speedToward = Vector2.Dot(velocity, direction);

            float slowdown = MathHelper.Clamp((distance - GreenGreenGrassOfHomePlayer.MinimumDistance) / (GreenGreenGrassOfHomePlayer.EffectRadius - GreenGreenGrassOfHomePlayer.MinimumDistance), 0f, 1f);
            return velocity - direction * speedToward * (1f - slowdown);
        }

        private bool SomeoneNearby(int side)
        {
            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player player = Main.player[p];
                if (player.active && !player.dead && IsCloseOnSide(player.Center, side))
                    return true;
            }
            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC other = Main.npc[n];
                if (other.active && other.whoAmI != NPC.whoAmI && IsCloseOnSide(other.Center, side))
                    return true;
            }
            return false;
        }

        private bool IsCloseOnSide(Vector2 position, int side)
        {
            float xDistance = position.X - NPC.Center.X;
            return Math.Sign(xDistance) == side && Math.Abs(xDistance) <= AvoidDistance && Math.Abs(position.Y - NPC.Center.Y) <= 3f * 16f;
        }

        public override Color? GetAlpha(Color drawColor)
        {
            return Color.Lerp(drawColor, Color.White, 0.5f);
        }

        public override void FindFrame(int frameHeight)
        {
            NPC.spriteDirection = NPC.direction;
            NPC.frame.Width = Terraria.GameContent.TextureAssets.Npc[Type].Width();
            NPC.frame.Height = frameHeight;
            NPC.frame.Y = 0;
        }

        public override bool? CanBeCaughtBy(Item item, Player player)
        {
            if (!GreenGreenGrassOfHomePlayer.HasWhitesnakeOut(player))
                return false;

            return null;
        }

        public override void OnCaughtBy(Player player, Item item, bool failed)
        {
            if (failed)
                return;

            if (Main.netMode == NetmodeID.SinglePlayer || Owner == Main.myPlayer)
                DiosBone.UseUpFullBone(Main.LocalPlayer);
            else
                ModNetHandler.PlayerSync.SendGreenBabyCaught(-1, Main.myPlayer, (byte)Owner);
        }

        public static void SpawnFor(int owner)
        {
            if (FindFor(owner) != null)
                return;

            int tileX = Main.maxTilesX / 2;
            int tileY = FindSurface(tileX);
            NPC.NewNPC(Main.player[owner].GetSource_FromThis(), tileX * 16 + 8, tileY * 16, ModContent.NPCType<GreenBabyNPC>(), ai0: owner, ai3: tileX);
        }

        private static int FindSurface(int tileX)
        {
            for (int tileY = Math.Max(50, Main.spawnTileY - 60); tileY < Main.maxTilesY - 200; tileY++)
            {
                if (WorldGen.SolidTile(tileX, tileY))
                    return tileY;
            }
            return (int)Main.worldSurface;
        }

        public static NPC FindFor(int owner)
        {
            int type = ModContent.NPCType<GreenBabyNPC>();
            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (npc.active && npc.type == type && (int)npc.ai[0] == owner)
                    return npc;
            }
            return null;
        }
    }
}
