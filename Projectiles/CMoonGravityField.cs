using JoJoStands.Projectiles.PlayerStands.CMoon;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Projectiles
{
    public class CMoonGravityField : ModProjectile
    {
        public override string Texture => Mod.Name + "/Extras/EmptyTexture";

        public const int ModeUp = 0;
        public const int ModeDown = 1;
        public const int ModeLeft = 2;
        public const int ModeRight = 3;
        public const int ModeRepel = 4;

        public const int AnchorPlayer = 0;
        public const int AnchorStand = 1;

        public const int Toggled = -1;

        public const float Radius = 20f * 16f;
        public const float ToggledShiftRadius = 28f * 16f;
        public const float ShiftAcceleration = 0.25f;
        public const float ShiftMaxSpeed = 7f;
        private const float RepelAcceleration = 0.5f;
        private const float RepelMaxSpeed = 12f;
        public const float NPCGravity = 0.3f;
        private const float BossStrength = 0.35f;
        private const float ProjectileRepelAcceleration = 1.2f;
        private const float ProjectileMinSpeedLimit = 6f;
        private const int RepulsionPulseTime = 40;

        private static readonly HashSet<int> UnrepelableProjectiles = new HashSet<int>()
        {
            ProjectileID.EyeBeam,
            ProjectileID.PhantasmalDeathray,
            ProjectileID.SaucerDeathray,
        };

        private int standIndex = -1;

        private int Mode => (int)Projectile.ai[0];
        private bool IsToggled => (int)Projectile.ai[1] == Toggled;
        private float CurrentRadius => Mode != ModeRepel && IsToggled ? ToggledShiftRadius : Radius;

        public override void SetDefaults()
        {
            Projectile.width = 2;
            Projectile.height = 2;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 60;
        }

        public override void AI()
        {
            if (Projectile.localAI[0] == 0f)
            {
                Projectile.localAI[0] = 1f;
                Projectile.timeLeft = IsToggled ? 2 : (int)Projectile.ai[1];
            }
            Projectile.localAI[1]++;

            Player owner = Main.player[Projectile.owner];
            if (!owner.active || owner.dead)
            {
                Projectile.Kill();
                return;
            }

            Projectile stand = FindOwnersStand();
            if (stand != null)
                (stand.ModProjectile as CMoonStand).RegisterField(Projectile, Mode == ModeRepel);
            if (IsToggled)
            {
                if (stand == null)
                {
                    Projectile.Kill();
                    return;
                }
                Projectile.timeLeft = 2;
            }
            Projectile.Center = (int)Projectile.ai[2] == AnchorStand && stand != null ? stand.Center : owner.Center;

            float radius = CurrentRadius;
            float radiusSQ = radius * radius;
            bool visible = !Main.dedServ && CMoonGravityShift.NearScreen(Projectile.Center, radius);
            if (visible)
                SpawnFieldDust(radius);

            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (!CanAffectNPC(npc, radiusSQ))
                    continue;

                if (Mode == ModeRepel || npc.boss)
                {
                    float strength = npc.boss ? BossStrength : 1f;
                    npc.velocity = ApplyGravity(npc.velocity, npc.Center, npc.noGravity ? 0f : NPCGravity, strength);
                }
                if (Mode != ModeRepel)
                {
                    bool canRotate = !npc.noGravity && npc.realLife < 0 && npc.aiStyle != NPCAIStyleID.Worm;
                    if (canRotate || !npc.boss)
                        npc.GetGlobalNPC<CMoonGlobalNPC>().MarkShifted(Mode, !npc.boss, canRotate);
                }
                if (Main.netMode == NetmodeID.Server && Projectile.timeLeft % 10 == 0)
                    npc.netUpdate = true;
            }

            if (JoJoStands.StandPvPMode && Main.netMode != NetmodeID.SinglePlayer)
            {
                for (int p = 0; p < Main.maxPlayers; p++)
                {
                    Player player = Main.player[p];
                    if (p == Projectile.owner || !player.active || player.dead || player.DistanceSQ(Projectile.Center) > radiusSQ || !player.InOpposingTeam(owner))
                        continue;

                    if (Mode == ModeRepel)
                        player.velocity = ApplyGravity(player.velocity, player.Center, player.gravity, 1f);
                    else
                        player.GetModPlayer<CMoonPlayer>().MarkShifted(Mode);
                }
            }

            if (Mode == ModeRepel)
            {
                RepelProjectiles(radiusSQ, visible);
                if (visible)
                    RepulsionEffects(radius);
            }
        }

        private void RepelProjectiles(float radiusSQ, bool visible)
        {
            Player owner = Main.player[Projectile.owner];
            for (int p = 0; p < Main.maxProjectiles; p++)
            {
                Projectile proj = Main.projectile[p];
                if (!proj.active || proj.velocity == Vector2.Zero || proj.DistanceSQ(Projectile.Center) > radiusSQ)
                    continue;

                bool enemyProjectile = CanRepelProjectile(proj);
                bool pvpProjectile = !enemyProjectile && CanRepelPvPProjectile(proj, owner);
                if (!enemyProjectile && !pvpProjectile)
                    continue;

                Vector2 away = proj.Center - Projectile.Center;
                if (away == Vector2.Zero)
                    continue;

                float oldSpeed = proj.velocity.Length();
                proj.velocity += Vector2.Normalize(away) * ProjectileRepelAcceleration;
                float speedLimit = Math.Max(oldSpeed, ProjectileMinSpeedLimit);
                if (proj.velocity.LengthSquared() > speedLimit * speedLimit)
                    proj.velocity = Vector2.Normalize(proj.velocity) * speedLimit;

                if (visible && Main.rand.NextBool(6))
                {
                    Dust spark = Dust.NewDustPerfect(proj.Center, DustID.GreenTorch, Vector2.Normalize(away) * 3f, Scale: 1.3f);
                    spark.noGravity = true;
                }

                bool ownsProjectile = enemyProjectile ? Main.netMode == NetmodeID.Server : Main.netMode == NetmodeID.MultiplayerClient;
                if (ownsProjectile && Projectile.timeLeft % 10 == 0)
                    proj.netUpdate = true;
            }
        }

        private bool CanRepelProjectile(Projectile proj)
        {
            return proj.hostile && !proj.friendly && !IsBeam(proj);
        }

        private bool CanRepelPvPProjectile(Projectile proj, Player fieldOwner)
        {
            if (!JoJoStands.StandPvPMode || Main.netMode != NetmodeID.MultiplayerClient || proj.owner != Main.myPlayer || Projectile.owner == Main.myPlayer)
                return false;
            if (!proj.friendly || proj.hostile || proj.damage <= 0)
                return false;
            if (!Main.LocalPlayer.InOpposingTeam(fieldOwner))
                return false;
            if (proj.minion || proj.sentry || Main.projPet[proj.type] || proj.ownerHitCheck || ProjectileID.Sets.IsAWhip[proj.type])
                return false;
            return proj.aiStyle != ProjAIStyleID.Yoyo && proj.aiStyle != ProjAIStyleID.Flail && proj.aiStyle != ProjAIStyleID.Spear && !IsBeam(proj);
        }

        private static bool IsBeam(Projectile proj)
        {
            return proj.aiStyle == ProjAIStyleID.ThickLaser || proj.aiStyle == ProjAIStyleID.MartianDeathRay || UnrepelableProjectiles.Contains(proj.type);
        }

        private Projectile FindOwnersStand()
        {
            if (standIndex >= 0)
            {
                Projectile cached = Main.projectile[standIndex];
                if (cached.active && cached.owner == Projectile.owner && cached.ModProjectile is CMoonStand)
                    return cached;
                standIndex = -1;
            }

            for (int p = 0; p < Main.maxProjectiles; p++)
            {
                Projectile stand = Main.projectile[p];
                if (stand.active && stand.owner == Projectile.owner && stand.ModProjectile is CMoonStand)
                {
                    standIndex = p;
                    return stand;
                }
            }
            return null;
        }

        private bool CanAffectNPC(NPC npc, float radiusSQ)
        {
            if (!npc.active || npc.friendly || npc.townNPC || npc.lifeMax <= 5 || npc.DistanceSQ(Projectile.Center) > radiusSQ)
                return false;
            if (npc.realLife >= 0 && npc.realLife != npc.whoAmI)
                return false;
            return !NPCID.Sets.CountsAsCritter[npc.type];
        }

        private Vector2 ApplyGravity(Vector2 velocity, Vector2 center, float normalGravity, float strength)
        {
            bool repel = Mode == ModeRepel;
            float acceleration = repel ? RepelAcceleration : ShiftAcceleration;
            float maxSpeed = repel ? RepelMaxSpeed : ShiftMaxSpeed;
            Vector2 direction = GetDirection(center);
            velocity += direction * acceleration * strength;
            if (direction.Y < 0f)
                velocity.Y += direction.Y * normalGravity;

            if (velocity.LengthSquared() > maxSpeed * maxSpeed)
                velocity = Vector2.Normalize(velocity) * maxSpeed;
            return velocity;
        }

        private Vector2 GetDirection(Vector2 center)
        {
            if (Mode != ModeRepel)
                return CMoonGravityShift.GetDirection(Mode);

            Vector2 away = center - Projectile.Center;
            return away == Vector2.Zero ? -Vector2.UnitY : Vector2.Normalize(away);
        }

        private void SpawnFieldDust(float radius)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 dustPosition = Projectile.Center + Main.rand.NextVector2CircularEdge(radius, radius) * Main.rand.NextFloat(0.3f, 1f);
                Dust dust = Dust.NewDustPerfect(dustPosition, DustID.GreenTorch, GetDirection(dustPosition) * 3f, Scale: 1.4f);
                dust.noGravity = true;
            }
        }

        private void RepulsionEffects(float radius)
        {
            int age = (int)Projectile.localAI[1];
            if (age == 1)
            {
                Ring(48, 14f, 2.2f);
                SoundEngine.PlaySound(SoundID.DD2_WitherBeastAuraPulse, Projectile.Center);
            }
            else if (age % RepulsionPulseTime == 0)
            {
                Ring(24, 9f, 1.5f);
            }
        }

        private void Ring(int count, float speed, float scale)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 direction = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / count);
                Dust dust = Dust.NewDustPerfect(Projectile.Center + direction * 16f, DustID.GreenTorch, direction * speed, Scale: scale);
                dust.noGravity = true;
                dust.fadeIn = 1.2f;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            return false;
        }
    }
}
