using JoJoStands.Networking;
using JoJoStands.Projectiles;
using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Buffs.Debuffs
{
    public class InsideOut : JoJoBuff
    {
        public override string Texture => Mod.Name + "/Buffs/Debuffs/MissingOrgans";

        public const int NPCDuration = 60 * 60 * 60;
        public const int PlayerDuration = 8 * 60;
        public const int ToggleBuffer = (int)(2.5f * 60);
        private const float BossMaxHealthPercent = 0.01f;
        private const float EnemyMaxHealthPercent = 0.05f;
        private const int MinimumDamagePerSecond = 30;
        public const float DamageTakenMultiplier = 1.05f;

        private static readonly uint[] lastPunchedTime = new uint[Main.maxNPCs];

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            BuffID.Sets.CanBeRemovedByNetMessage[Type] = true;
        }

        public static void ToggleOnNPC(NPC npc)
        {
            uint now = Main.GameUpdateCount;
            bool canToggle = now - lastPunchedTime[npc.whoAmI] >= ToggleBuffer;
            lastPunchedTime[npc.whoAmI] = now;
            if (!canToggle)
                return;

            int type = ModContent.BuffType<InsideOut>();
            if (npc.HasBuff(type))
                npc.RequestBuffRemoval(type);
            else
                npc.AddBuff(type, NPCDuration);
        }

        public static void ApplyToPlayer(Player attacker, Player target)
        {
            int type = ModContent.BuffType<InsideOut>();
            target.AddBuff(type, PlayerDuration);
            SyncCall.SyncOtherPlayerDebuff(attacker.whoAmI, target.whoAmI, type, PlayerDuration);
        }

        public override void UpdateBuffOnPlayer(Player player)
        {
            if (player.lifeRegen > 0)
                player.lifeRegen = 0;

            player.lifeRegenTime = 0;
            player.lifeRegen -= 30;
            player.statDefense *= 0.75f;
            if (Main.rand.NextBool(3))
                Dust.NewDust(player.position, player.width, player.height, DustID.Blood, player.velocity.X * -0.5f, player.velocity.Y * -0.5f);
        }

        public override void UpdateBuffOnNPC(NPC npc)
        {
            npc.GetGlobalNPC<CMoonGlobalNPC>().insideOutTick = Main.GameUpdateCount;
            if (npc.lifeRegen > 0)
                npc.lifeRegen = 0;

            float percentPerTwoSeconds = npc.boss ? BossMaxHealthPercent : EnemyMaxHealthPercent;
            int damagePerSecond = Math.Max(MinimumDamagePerSecond, (int)(npc.lifeMax * percentPerTwoSeconds / 2f));
            npc.lifeRegen -= damagePerSecond * 2;
            npc.lifeRegenExpectedLossPerSecond = damagePerSecond;
            npc.defense = (int)(npc.defense * 0.75f);
            if (Main.rand.NextBool(3))
                Dust.NewDust(npc.position, npc.width, npc.height, DustID.Blood, npc.velocity.X * -0.5f, npc.velocity.Y * -0.5f);
        }
    }
}
