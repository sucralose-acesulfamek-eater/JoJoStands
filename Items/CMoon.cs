using JoJoStands.Items.CraftingMaterials;
using JoJoStands.Projectiles.PlayerStands.CMoon;
using JoJoStands.Tiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Items
{
    public class CMoon : StandItemClass
    {
        public override int StandSpeed => 10;
        public override int StandType => 1;
        public override string StandIdentifierName => "CMoon";
        public override int StandTier => 6;
        public static readonly Color CMoonTierColor = new Color(120, 200, 90);
        public override Color StandTierDisplayColor => CMoonTierColor;

        public override string Texture
        {
            get { return Mod.Name + "/Items/CMoon"; }
        }

        public override void SetDefaults()
        {
            Item.damage = 110;
            Item.width = 32;
            Item.height = 32;
            Item.maxStack = 1;
            Item.value = 0;
            Item.noUseGraphic = true;
            Item.rare = ItemRarityID.Yellow;
        }

        public override bool ManualStandSpawning(Player player)
        {
            Projectile.NewProjectile(player.GetSource_FromThis(), player.position, player.velocity, ModContent.ProjectileType<CMoonStand>(), 0, 0f, Main.myPlayer);
            return true;
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<WhitesnakeFinal>())
                .AddIngredient(ModContent.ItemType<GreenBaby>())
                .AddIngredient(ModContent.ItemType<TaintedLifeforce>())
                .AddTile(ModContent.TileType<RemixTableTile>())
                .Register();
        }
    }
}
