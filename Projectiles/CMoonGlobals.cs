using JoJoStands.Buffs.Debuffs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Projectiles
{
    public class CMoonGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        public uint insideOutTick;

        private int shiftMode = -1;
        private int shiftTimer;
        private bool shiftPhysics;
        private bool shiftRotates;
        private float pullSpeed;
        private Vector2 lastPosition;
        private float visualRotation;
        private float savedRotation;
        private bool wasInsideOut;

        public void MarkShifted(int mode, bool physics, bool rotates)
        {
            shiftMode = mode;
            shiftPhysics = physics;
            shiftRotates = rotates;
            shiftTimer = 1;
        }

        public override void PostAI(NPC npc)
        {
            if (shiftTimer > 0)
            {
                shiftTimer--;
                if (shiftPhysics)
                    npc.velocity = CMoonGravityShift.Pull(npc.velocity, npc.position, ref lastPosition, ref pullSpeed, shiftMode, npc.noGravity ? 0f : CMoonGravityField.NPCGravity);
            }
            else
            {
                shiftMode = -1;
                pullSpeed = 0f;
            }

            if (Main.dedServ)
                return;

            visualRotation = CMoonGravityShift.StepRotation(visualRotation, shiftRotates ? CMoonGravityShift.GetRotation(shiftMode) : 0f);

            bool insideOut = Main.GameUpdateCount - insideOutTick <= 1;
            if (insideOut != wasInsideOut)
            {
                wasInsideOut = insideOut;
                CMoonGravityShift.InsideOutBurst(npc.Center, npc.width, insideOut);
            }
        }

        public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
        {
            if (npc.HasBuff<InsideOut>())
                modifiers.FinalDamage *= InsideOut.DamageTakenMultiplier;
        }

        public override bool PreDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            savedRotation = npc.rotation;
            npc.rotation += visualRotation;
            return true;
        }

        public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            npc.rotation = savedRotation;
        }

        public override void DrawEffects(NPC npc, ref Color drawColor)
        {
            if (wasInsideOut)
                drawColor = CMoonGravityShift.InsideOutTint(drawColor);
        }
    }

    public class CMoonPlayer : ModPlayer
    {
        private int shiftMode = -1;
        private int shiftTimer;
        private float pullSpeed;
        private Vector2 lastPosition;
        private float visualRotation;
        private bool wasInsideOut;

        public void MarkShifted(int mode)
        {
            shiftMode = mode;
            shiftTimer = 1;
        }

        public override void PreUpdateMovement()
        {
            if (shiftTimer > 0)
            {
                shiftTimer--;
                Player.velocity = CMoonGravityShift.Pull(Player.velocity, Player.position, ref lastPosition, ref pullSpeed, shiftMode, Player.gravity);
            }
            else
            {
                shiftMode = -1;
                pullSpeed = 0f;
            }
        }

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            if (Player.HasBuff<InsideOut>())
                modifiers.FinalDamage *= InsideOut.DamageTakenMultiplier;
        }

        public override void PostUpdate()
        {
            if (Main.dedServ)
                return;

            bool wasRotated = visualRotation != 0f;
            visualRotation = CMoonGravityShift.StepRotation(visualRotation, CMoonGravityShift.GetRotation(shiftMode));
            if (visualRotation != 0f || wasRotated)
            {
                Player.fullRotation = visualRotation;
                Player.fullRotationOrigin = Player.Size / 2f;
            }

            bool insideOut = Player.HasBuff(ModContent.BuffType<InsideOut>());
            if (insideOut != wasInsideOut)
            {
                wasInsideOut = insideOut;
                CMoonGravityShift.InsideOutBurst(Player.Center, Player.width, insideOut);
            }
        }

        public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
        {
            if (!wasInsideOut)
                return;

            float pulse = CMoonGravityShift.InsideOutPulse();
            g *= 1f - 0.5f * pulse;
            b *= 1f - 0.45f * pulse;
        }
    }

    public static class CMoonGravityShift
    {
        private const float TurnSpeed = 0.2f;
        private const float SidewaysDrag = 0.9f;
        private const float LandingCheckSpeed = 1f;

        public static Vector2 GetDirection(int mode)
        {
            switch (mode)
            {
                case CMoonGravityField.ModeUp:
                    return -Vector2.UnitY;
                case CMoonGravityField.ModeDown:
                    return Vector2.UnitY;
                case CMoonGravityField.ModeLeft:
                    return -Vector2.UnitX;
                case CMoonGravityField.ModeRight:
                    return Vector2.UnitX;
                default:
                    return Vector2.Zero;
            }
        }

        public static Vector2 Pull(Vector2 velocity, Vector2 position, ref Vector2 lastPosition, ref float pullSpeed, int mode, float normalGravity)
        {
            Vector2 direction = GetDirection(mode);
            if (direction == Vector2.Zero)
                return velocity;

            if (pullSpeed > LandingCheckSpeed)
            {
                float moved = Vector2.Dot(position - lastPosition, direction);
                if (moved < pullSpeed * 0.5f)
                    pullSpeed = Math.Max(moved, 0f);
            }
            lastPosition = position;
            pullSpeed = Math.Min(pullSpeed + CMoonGravityField.ShiftAcceleration, CMoonGravityField.ShiftMaxSpeed);

            float along = Vector2.Dot(velocity, direction);
            Vector2 sideways = velocity - direction * along;
            if (direction.X != 0f)
            {
                sideways.Y -= normalGravity;
                sideways *= SidewaysDrag;
            }
            return direction * Math.Max(along, pullSpeed) + sideways;
        }

        public static float GetRotation(int mode)
        {
            switch (mode)
            {
                case CMoonGravityField.ModeUp:
                    return MathHelper.Pi;
                case CMoonGravityField.ModeLeft:
                    return MathHelper.PiOver2;
                case CMoonGravityField.ModeRight:
                    return -MathHelper.PiOver2;
                default:
                    return 0f;
            }
        }

        public static float StepRotation(float current, float target)
        {
            if (current == target)
                return current;

            float difference = MathHelper.WrapAngle(target - current);
            if (Math.Abs(difference) < 0.01f)
                return target;
            return MathHelper.WrapAngle(current + difference * TurnSpeed);
        }

        public static float InsideOutPulse()
        {
            return 0.75f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 6f);
        }

        public static Color InsideOutTint(Color drawColor)
        {
            Color flesh = new Color(170, 30, 45, drawColor.A);
            return Color.Lerp(drawColor, flesh.MultiplyRGB(drawColor), 0.55f * InsideOutPulse());
        }

        public static void InsideOutBurst(Vector2 center, int width, bool turnedInsideOut)
        {
            if (!NearScreen(center, 100f))
                return;

            int count = Math.Clamp(width / 2, 14, 40);
            for (int i = 0; i < count; i++)
            {
                Vector2 offset = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / count);
                float speed = Main.rand.NextFloat(2f, 5f);
                Dust dust;
                if (turnedInsideOut)
                {
                    dust = Dust.NewDustPerfect(center, DustID.Blood, offset * speed, Scale: Main.rand.NextFloat(1.2f, 1.8f));
                }
                else
                {
                    dust = Dust.NewDustPerfect(center + offset * width * 0.8f, DustID.GreenTorch, -offset * speed * 0.6f, Scale: 1.4f);
                    dust.noGravity = true;
                }
            }
            if (turnedInsideOut)
            {
                for (int i = 0; i < 6; i++)
                    Dust.NewDustPerfect(center, DustID.Bone, Main.rand.NextVector2Circular(4f, 4f), Scale: 1.1f);
            }
            SoundEngine.PlaySound((turnedInsideOut ? SoundID.NPCDeath1 : SoundID.Item4).WithVolumeScale(0.6f), center);
        }

        public static bool NearScreen(Vector2 position, float padding)
        {
            return position.X > Main.screenPosition.X - padding && position.X < Main.screenPosition.X + Main.screenWidth + padding
                && position.Y > Main.screenPosition.Y - padding && position.Y < Main.screenPosition.Y + Main.screenHeight + padding;
        }
    }
}
