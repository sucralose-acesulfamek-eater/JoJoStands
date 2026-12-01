using JoJoStands.Buffs.Debuffs;
using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace JoJoStands.NPCs.Critters
{
    public class GreenGreenGrassOfHomePlayer : ModPlayer
    {
        public const float EffectRadius = 15f * 16f;
        public const float MinimumDistance = 3f * 16f;
        private const int MessageCooldown = 15 * 60;

        private int messageTimer = 0;

        public static bool HasWhitesnakeOut(Player player)
        {
            MyPlayer mPlayer = player.GetModPlayer<MyPlayer>();
            return mPlayer.standOut && mPlayer.standName == "Whitesnake";
        }

        public override void PreUpdateMovement()
        {
            if (messageTimer > 0)
                messageTimer--;
            if (Player.whoAmI != Main.myPlayer || Main.GameUpdateCount - GreenBabyNPC.LastAliveTick > 2 || HasWhitesnakeOut(Player))
                return;

            int type = ModContent.NPCType<GreenBabyNPC>();
            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (!npc.active || npc.type != type)
                    continue;

                float xDistance = npc.Center.X - Player.Center.X;
                float distance = Math.Abs(xDistance);
                if (distance > EffectRadius || Math.Abs(npc.Center.Y - Player.Center.Y) > EffectRadius)
                    continue;

                Player.AddBuff(ModContent.BuffType<GreenGreenGrassOfHome>(), 2);

                bool movingToward = Player.velocity.X != 0f && Math.Sign(Player.velocity.X) == Math.Sign(xDistance);
                if (!movingToward)
                    continue;

                float slowdown = MathHelper.Clamp((distance - MinimumDistance) / (EffectRadius - MinimumDistance), 0f, 1f);
                Player.velocity.X *= slowdown;

                if (messageTimer <= 0 && distance < EffectRadius / 2f)
                {
                    messageTimer = MessageCooldown;
                    CombatText.NewText(Player.getRect(), new Color(120, 220, 120), Language.GetTextValue("Mods.JoJoStands.MiscText.GreenBabyCantGetCloser"));
                }
            }
        }
    }
}
