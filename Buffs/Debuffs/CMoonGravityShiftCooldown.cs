using Terraria;
using Terraria.ID;

namespace JoJoStands.Buffs.Debuffs
{
    public class CMoonGravityShiftCooldown : JoJoBuff
    {
        public override string Texture => Mod.Name + "/Buffs/Debuffs/AbilityCooldown";

        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.persistentBuff[Type] = true;
            BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
        }
    }
}
