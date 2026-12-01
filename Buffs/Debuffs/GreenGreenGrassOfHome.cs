using Terraria;
using Terraria.ID;

namespace JoJoStands.Buffs.Debuffs
{
    public class GreenGreenGrassOfHome : JoJoBuff
    {
        public override string Texture => Mod.Name + "/Buffs/Debuffs/Aging";

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.buffNoSave[Type] = true;
            Main.buffNoTimeDisplay[Type] = true;
            BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
        }
    }
}
