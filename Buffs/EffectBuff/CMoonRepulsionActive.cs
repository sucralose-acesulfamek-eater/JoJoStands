using Terraria;
using Terraria.ID;

namespace JoJoStands.Buffs.EffectBuff
{
    public class CMoonRepulsionActive : JoJoBuff
    {
        public override string Texture => Mod.Name + "/Buffs/EffectBuff/BelieveInMe";

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.buffNoSave[Type] = true;
            BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
        }

        public override void UpdateBuffOnPlayer(Player player)
        {
            if (Main.rand.NextBool(2))
            {
                int dustIndex = Dust.NewDust(player.position, player.width, player.height, DustID.GreenTorch, Scale: 1.2f);
                Main.dust[dustIndex].noGravity = true;
                Main.dust[dustIndex].velocity = Main.rand.NextVector2Circular(2f, 2f);
            }
        }
    }
}
