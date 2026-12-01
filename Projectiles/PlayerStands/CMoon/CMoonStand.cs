using JoJoStands.Buffs.Debuffs;
using JoJoStands.Buffs.EffectBuff;
using JoJoStands.Networking;
using Microsoft.Xna.Framework;
using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Projectiles.PlayerStands.CMoon
{
    public class CMoonStand : StandClass
    {
        public override int PunchDamage => 110;
        public override int PunchTime => 10;
        public override int HalfStandHeight => 57;
        public override int FistID => Fists.CMoon;
        public override int TierNumber => 5;
        public override Vector2 StandOffset => new Vector2(26, 0);
        public override float MaxDistance => 148f;
        public override StandAttackType StandType => StandAttackType.Melee;
        public new AnimationState currentAnimationState;
        public new AnimationState oldAnimationState;

        private const string TexturePath = "JoJoStands/Projectiles/PlayerStands/CMoon";
        private const string TexturePrefix = "CMoon_";
        private const int GravityAnimationTime = 40;

        private const int HeavyPunchFrames = 5;
        private const int HeavyPunchHitFrame = 2;
        private const float HeavyPunchDamageMultiplier = 2f;
        private const float HeavyPunchKnockback = 8f;
        private int HeavyPunchFrameTime => Math.Max(4, newPunchTime * 4 / 5);

        protected virtual bool ClassicMoveset => false;

        private const int GravityShiftDuration = 6 * 60;
        private const int GravityShiftCooldown = 30;
        private const int RepulsionDuration = 10 * 60;
        private const int RepulsionCooldown = 20;

        private const float RemoteControlMaxDistance = 60f * 16f;
        private const float RemoteMoveSpeed = 6f;
        private const float RemoteAutoPunchRange = 6f * 16f;

        public new enum AnimationState
        {
            Idle,
            Attack,
            Pose,
            Gravity,
            HeavyPunch
        }

        public override void AI()
        {
            SelectAnimation();
            UpdateStandInfo();
            UpdateStandSync();
            if (shootCount > 0)
                shootCount--;

            Player player = Main.player[Projectile.owner];
            MyPlayer mPlayer = player.GetModPlayer<MyPlayer>();
            if (mPlayer.standOut)
                Projectile.timeLeft = 2;

            if (mPlayer.standControlStyle == MyPlayer.StandControlStyle.Manual)
            {
                if (Projectile.owner == Main.myPlayer)
                {
                    if (PlayerLeftClick())
                    {
                        if (ClassicMoveset)
                        {
                            currentAnimationState = AnimationState.Attack;
                            Punch();
                        }
                        else
                            HeavyPunch(player);
                    }
                    else
                    {
                        attacking = false;
                        currentAnimationState = AnimationState.Idle;
                    }
                }
                if (!attacking)
                    StayBehind();

                HandleGravityAbilities(player, mPlayer, CMoonGravityField.AnchorPlayer);
                if (SecondSpecialKeyPressed(false))
                    SetControlStyle(player, mPlayer, MyPlayer.StandControlStyle.Remote);
            }
            else if (mPlayer.standControlStyle == MyPlayer.StandControlStyle.Remote)
            {
                RemoteControlAI(player, mPlayer);
                HandleGravityAbilities(player, mPlayer, CMoonGravityField.AnchorStand);
                if (SecondSpecialKeyPressed(false))
                    SetControlStyle(player, mPlayer, MyPlayer.StandControlStyle.Manual);
            }
            else if (mPlayer.standControlStyle == MyPlayer.StandControlStyle.Auto)
            {
                BasicPunchAI();
                if (!attacking)
                    currentAnimationState = AnimationState.Idle;
                else
                    currentAnimationState = AnimationState.Attack;
            }

            if (JustStartedGravityAbility())
                currentAnimationState = AnimationState.Gravity;
            if (mPlayer.posing)
                currentAnimationState = AnimationState.Pose;
        }

        private void HeavyPunch(Player player)
        {
            attacking = true;
            currentAnimationState = AnimationState.HeavyPunch;
            Vector2 targetPosition = Main.MouseWorld;
            Projectile.spriteDirection = Projectile.direction = targetPosition.X > Projectile.Center.X ? 1 : -1;
            Vector2 toTarget = targetPosition - Projectile.Center;
            if (toTarget.Length() > 12f)
                Projectile.velocity = player.velocity + Vector2.Normalize(toTarget) * 5f;
            else
                Projectile.velocity = Vector2.Zero;

            if (Projectile.frame == HeavyPunchHitFrame && shootCount <= 0)
            {
                shootCount += HeavyPunchFrameTime * (HeavyPunchFrames - HeavyPunchHitFrame);
                Vector2 shootVel = toTarget == Vector2.Zero ? new Vector2(0f, 1f) : Vector2.Normalize(toTarget);
                shootVel *= ProjectileSpeed;
                int projIndex = Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, shootVel, ModContent.ProjectileType<Fists>(), (int)(newPunchDamage * HeavyPunchDamageMultiplier), HeavyPunchKnockback, Projectile.owner, FistID, TierNumber);
                Main.projectile[projIndex].netUpdate = true;
                PlayPunchSound();
            }
            LimitDistance();
            Projectile.netUpdate = true;
        }

        private int shiftFieldIndex = -1;
        private int repulsionFieldIndex = -1;
        private uint shiftFieldSeen;
        private uint repulsionFieldSeen;

        public void RegisterField(Projectile field, bool repulsion)
        {
            if (repulsion)
            {
                repulsionFieldIndex = field.whoAmI;
                repulsionFieldSeen = Main.GameUpdateCount;
            }
            else
            {
                shiftFieldIndex = field.whoAmI;
                shiftFieldSeen = Main.GameUpdateCount;
            }
        }

        private bool JustStartedGravityAbility()
        {
            Projectile shiftField = FindOwnField(false);
            Projectile repulsionField = FindOwnField(true);
            return (shiftField != null && shiftField.localAI[1] < GravityAnimationTime) || (repulsionField != null && repulsionField.localAI[1] < GravityAnimationTime);
        }

        private Projectile FindOwnField(bool repulsion)
        {
            int index = repulsion ? repulsionFieldIndex : shiftFieldIndex;
            uint seen = repulsion ? repulsionFieldSeen : shiftFieldSeen;
            if (index < 0 || Main.GameUpdateCount - seen > 1)
                return null;

            Projectile field = Main.projectile[index];
            if (field.active && field.owner == Projectile.owner && field.type == ModContent.ProjectileType<CMoonGravityField>())
                return field;
            return null;
        }

        private void HandleGravityAbilities(Player player, MyPlayer mPlayer, int anchor)
        {
            if (Projectile.owner != Main.myPlayer)
                return;

            if (ClassicMoveset)
            {
                HandleClassicGravityAbilities(player, mPlayer, anchor);
                return;
            }

            Projectile shiftField = FindOwnField(false);
            bool repulsionActive = player.HasBuff(ModContent.BuffType<CMoonRepulsionActive>());
            if (shiftField != null)
                player.AddBuff(ModContent.BuffType<CMoonGravityShiftActive>(), 2);
            if (mPlayer.posing)
                return;

            Vector2 fieldCenter = anchor == CMoonGravityField.AnchorStand ? Projectile.Center : player.Center;
            if (Main.mouseRight && Main.mouseRightRelease)
            {
                if (shiftField != null)
                {
                    shiftField.Kill();
                    shiftFieldIndex = -1;
                }
                else if (!repulsionActive)
                    SpawnGravityField(fieldCenter, GetGravityModeFromMouse(fieldCenter), CMoonGravityField.Toggled, anchor);
            }
            else if (SpecialKeyPressed(false) && !repulsionActive && !player.HasBuff(ModContent.BuffType<CMoonRepulsionCooldown>()))
            {
                if (shiftField != null)
                {
                    shiftField.Kill();
                    shiftFieldIndex = -1;
                    player.ClearBuff(ModContent.BuffType<CMoonGravityShiftActive>());
                }
                SpawnGravityField(fieldCenter, CMoonGravityField.ModeRepel, RepulsionDuration, anchor);
                player.AddBuff(ModContent.BuffType<CMoonRepulsionActive>(), RepulsionDuration);
                player.AddBuff(ModContent.BuffType<CMoonRepulsionCooldown>(), mPlayer.AbilityCooldownTime(RepulsionCooldown));
            }
        }

        private void HandleClassicGravityAbilities(Player player, MyPlayer mPlayer, int anchor)
        {
            bool fieldActive = player.HasBuff(ModContent.BuffType<CMoonGravityShiftActive>()) || player.HasBuff(ModContent.BuffType<CMoonRepulsionActive>());
            if (fieldActive || mPlayer.posing)
                return;

            Vector2 fieldCenter = anchor == CMoonGravityField.AnchorStand ? Projectile.Center : player.Center;
            if (Main.mouseRight && !player.HasBuff(ModContent.BuffType<CMoonGravityShiftCooldown>()))
            {
                SpawnGravityField(fieldCenter, GetGravityModeFromMouse(fieldCenter), GravityShiftDuration, anchor);
                player.AddBuff(ModContent.BuffType<CMoonGravityShiftActive>(), GravityShiftDuration);
                player.AddBuff(ModContent.BuffType<CMoonGravityShiftCooldown>(), mPlayer.AbilityCooldownTime(GravityShiftCooldown));
            }
            else if (SpecialKeyPressed(false) && !player.HasBuff(ModContent.BuffType<CMoonRepulsionCooldown>()))
            {
                SpawnGravityField(fieldCenter, CMoonGravityField.ModeRepel, RepulsionDuration, anchor);
                player.AddBuff(ModContent.BuffType<CMoonRepulsionActive>(), RepulsionDuration);
                player.AddBuff(ModContent.BuffType<CMoonRepulsionCooldown>(), mPlayer.AbilityCooldownTime(RepulsionCooldown));
            }
        }

        private void RemoteControlAI(Player player, MyPlayer mPlayer)
        {
            mPlayer.standRemoteModeCameraPosition = Projectile.Center - new Vector2(Main.screenWidth / 2f, Main.screenHeight / 2f);
            if (Projectile.owner == Main.myPlayer)
            {
                if (PlayerLeftClick())
                {
                    Vector2 toMouse = Main.MouseWorld - Projectile.Center;
                    if (toMouse.Length() > 8f)
                        Projectile.velocity = Vector2.Normalize(toMouse) * RemoteMoveSpeed;
                    else
                        Projectile.velocity = Vector2.Zero;
                }
                else
                {
                    Projectile.velocity *= 0.85f;
                }
                Projectile.netUpdate = true;
            }

            if (Vector2.Distance(Projectile.Center, player.Center) > RemoteControlMaxDistance)
                Projectile.velocity = Vector2.Normalize(player.Center - Projectile.Center) * RemoteMoveSpeed;

            NPC target = FindTargetNearStand(RemoteAutoPunchRange);
            if (target != null)
            {
                attacking = true;
                currentAnimationState = AnimationState.Attack;
                Projectile.spriteDirection = Projectile.direction = target.Center.X > Projectile.Center.X ? 1 : -1;
                if (Projectile.owner == Main.myPlayer && shootCount <= 0)
                {
                    shootCount += newPunchTime;
                    Vector2 shootVel = target.Center - Projectile.Center;
                    if (shootVel == Vector2.Zero)
                        shootVel = new Vector2(0f, 1f);
                    shootVel = Vector2.Normalize(shootVel) * ProjectileSpeed;
                    int projIndex = Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, shootVel, ModContent.ProjectileType<Fists>(), newPunchDamage, PunchKnockback, Projectile.owner, FistID, TierNumber);
                    Main.projectile[projIndex].netUpdate = true;
                    PlayPunchSound();
                }
            }
            else
            {
                attacking = false;
                currentAnimationState = AnimationState.Idle;
                if (Math.Abs(Projectile.velocity.X) > 0.5f)
                    Projectile.spriteDirection = Projectile.direction = Projectile.velocity.X > 0 ? 1 : -1;
            }
        }

        private NPC FindTargetNearStand(float range)
        {
            NPC closest = null;
            float closestDistance = range * range;
            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (!npc.active || !npc.CanBeChasedBy(this))
                    continue;

                float distance = npc.DistanceSQ(Projectile.Center);
                if (distance < closestDistance)
                {
                    closest = npc;
                    closestDistance = distance;
                }
            }
            return closest;
        }

        private void SetControlStyle(Player player, MyPlayer mPlayer, MyPlayer.StandControlStyle style)
        {
            mPlayer.standControlStyle = style;
            Projectile.velocity = Vector2.Zero;
            attacking = false;
            SyncCall.SyncControlStyle(player.whoAmI, style);
        }

        private int GetGravityModeFromMouse(Vector2 fieldCenter)
        {
            Vector2 toMouse = Main.MouseWorld - fieldCenter;
            if (Math.Abs(toMouse.X) > Math.Abs(toMouse.Y))
                return toMouse.X > 0f ? CMoonGravityField.ModeRight : CMoonGravityField.ModeLeft;
            else
                return toMouse.Y < 0f ? CMoonGravityField.ModeUp : CMoonGravityField.ModeDown;
        }

        private void SpawnGravityField(Vector2 center, int mode, int duration, int anchor)
        {
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, Vector2.Zero, ModContent.ProjectileType<CMoonGravityField>(), 0, 0f, Projectile.owner, mode, duration, anchor);
        }

        public override byte SendAnimationState() => (byte)currentAnimationState;
        public override void ReceiveAnimationState(byte state) => currentAnimationState = (AnimationState)state;

        public override void SelectAnimation()
        {
            if (oldAnimationState != currentAnimationState)
            {
                Projectile.frame = 0;
                Projectile.frameCounter = 0;
                oldAnimationState = currentAnimationState;
                Projectile.netUpdate = true;
            }

            if (currentAnimationState == AnimationState.Idle)
                PlayAnimation("Idle");
            else if (currentAnimationState == AnimationState.Attack)
                PlayAnimation("Attack");
            else if (currentAnimationState == AnimationState.Pose)
                PlayAnimation("Pose");
            else if (currentAnimationState == AnimationState.Gravity)
                PlayAnimation("Gravity");
            else if (currentAnimationState == AnimationState.HeavyPunch)
                PlayAnimation("HeavyPunch");
        }

        public override void PlayAnimation(string animationName)
        {
            if (Main.netMode != NetmodeID.Server)
                standTexture = GetStandTexture(TexturePath, TexturePrefix + animationName);

            if (animationName == "Idle")
                AnimateStand(animationName, 4, 30, true);
            else if (animationName == "Attack")
                AnimateStand(animationName, 4, newPunchTime, true);
            else if (animationName == "Pose")
                AnimateStand(animationName, 1, 10, true);
            else if (animationName == "Gravity")
                AnimateStand(animationName, 4, GravityAnimationTime / 4, false);
            else if (animationName == "HeavyPunch")
                AnimateStand(animationName, HeavyPunchFrames, HeavyPunchFrameTime, true);
        }
    }
}
