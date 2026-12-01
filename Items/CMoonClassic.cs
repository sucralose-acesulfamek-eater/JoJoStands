using JoJoStands.Projectiles.PlayerStands.CMoon;
using Terraria;
using Terraria.ModLoader;

namespace JoJoStands.Items
{
    public class CMoonClassic : CMoon
    {
        public override bool ManualStandSpawning(Player player)
        {
            Projectile.NewProjectile(player.GetSource_FromThis(), player.position, player.velocity, ModContent.ProjectileType<CMoonClassicStand>(), 0, 0f, Main.myPlayer);
            return true;
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<CMoon>())
                .Register();
            Recipe.Create(ModContent.ItemType<CMoon>())
                .AddIngredient(Type)
                .Register();
        }
    }
}
