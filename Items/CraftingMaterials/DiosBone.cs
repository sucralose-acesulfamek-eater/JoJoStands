using JoJoStands.Networking;
using JoJoStands.NPCs.Critters;
using Microsoft.Xna.Framework;
using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace JoJoStands.Items.CraftingMaterials
{
    public class DiosBone : ModItem
    {
        public const int SinnersNeeded = 36;

        public int sinnersCollected = 0;
        private int spawnCheckTimer = 0;
        private const int SpawnCheckInterval = 3 * 60;

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 1;
        }

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Yellow;
            Item.value = Item.sellPrice(gold: 2);
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            string sinnerText = Language.GetText("Mods.JoJoStands.Items.DiosBone.SinnerCount").Format(sinnersCollected, SinnersNeeded);
            tooltips.Add(new TooltipLine(Mod, "SinnerCount", sinnerText));
            if (sinnersCollected >= SinnersNeeded)
                tooltips.Add(new TooltipLine(Mod, "BabyReleased", Language.GetTextValue("Mods.JoJoStands.Items.DiosBone.BabyReleasedTooltip")));
        }

        public override void UpdateInventory(Player player)
        {
            if (player.whoAmI != Main.myPlayer || sinnersCollected < SinnersNeeded)
                return;

            if (spawnCheckTimer > 0)
            {
                spawnCheckTimer--;
                return;
            }
            spawnCheckTimer = SpawnCheckInterval;
            if (GreenBabyNPC.FindFor(player.whoAmI) != null)
                return;

            if (Main.netMode == NetmodeID.SinglePlayer)
                GreenBabyNPC.SpawnFor(player.whoAmI);
            else
                ModNetHandler.PlayerSync.SendSpawnGreenBaby(-1, player.whoAmI, (byte)player.whoAmI);
        }

        public override void SaveData(TagCompound tag)
        {
            tag["SinnersCollected"] = sinnersCollected;
        }

        public override void LoadData(TagCompound tag)
        {
            sinnersCollected = tag.GetInt("SinnersCollected");
        }

        public override void NetSend(BinaryWriter writer)
        {
            writer.Write(sinnersCollected);
        }

        public override void NetReceive(BinaryReader reader)
        {
            sinnersCollected = reader.ReadInt32();
        }

        public static bool IsSinner(NPC npc, Player player)
        {
            return NPC.downedPlantBoss && player.ZoneDungeon && !npc.friendly && !npc.townNPC && !npc.SpawnedFromStatue && npc.lifeMax > 5 && !NPCID.Sets.CountsAsCritter[npc.type];
        }

        public static void OnNPCKilled(NPC npc)
        {
            if (npc.lastInteraction < 0 || npc.lastInteraction >= Main.maxPlayers)
                return;

            Player player = Main.player[npc.lastInteraction];
            if (!player.active || !IsSinner(npc, player))
                return;

            if (Main.netMode == NetmodeID.SinglePlayer)
                AddSinner(player);
            else if (Main.netMode == NetmodeID.Server)
                ModNetHandler.PlayerSync.SendSinnerKill(player.whoAmI, -1);
        }

        public static void AddSinner(Player player)
        {
            for (int i = 0; i < Main.InventorySlotsTotal; i++)
            {
                Item item = player.inventory[i];
                if (item.IsAir || item.ModItem is not DiosBone bone || bone.sinnersCollected >= SinnersNeeded)
                    continue;

                bone.sinnersCollected++;
                if (bone.sinnersCollected >= SinnersNeeded)
                {
                    SoundEngine.PlaySound(SoundID.Item4, player.Center);
                    if (player.whoAmI == Main.myPlayer)
                        Main.NewText(Language.GetText("Mods.JoJoStands.Items.DiosBone.BabyReleased").Value, new Color(80, 220, 100));
                }
                return;
            }
        }

        public static void UseUpFullBone(Player player)
        {
            for (int i = 0; i < Main.InventorySlotsTotal; i++)
            {
                Item item = player.inventory[i];
                if (!item.IsAir && item.ModItem is DiosBone bone && bone.sinnersCollected >= SinnersNeeded)
                {
                    item.TurnToAir();
                    return;
                }
            }
        }
    }
}
