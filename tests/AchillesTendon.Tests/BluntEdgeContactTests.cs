using AchillesTendon.Logic;
using Xunit;

namespace AchillesTendon.Tests
{
    /// <summary>
    /// Headset run 2026-11-28: 62 katana swings reached the heel zone and were refused as Blunt (0.1 to 0.4 damage, up to
    /// 8 m/s), against 13 counted cuts. The game deals Blunt for many contacts of a blade. A blunt contact now counts when
    /// the touching part of the weapon is its cutting edge or point; a mace, a pommel, a fist or a kick still do not.
    /// </summary>
    public class BluntEdgeContactTests
    {
        private static readonly Vec3 Ankle = new Vec3(0.1f, 0.1f, 0f);

        private static HeelHitSettings Settings()
        {
            return new HeelHitSettings { ZoneRadius = 0.08f, ZoneBackOffset = 0.04f, ZoneHeightOffset = 0.03f, MaxHitAngle = 110f };
        }

        private static HeelHitInput BluntOnTheHeelFromBehind(bool byEdge)
        {
            var forward = new Vec3(0f, 0f, 1f);
            var settings = Settings();
            return new HeelHitInput
            {
                AttackerIsPlayer = true,
                TargetIsPlayer = false,
                Side = LegSide.Left,
                DamageType = HitDamageType.Blunt,
                ByEdge = byEdge,
                ContactPoint = HeelZone.Center(Ankle, forward, settings.ZoneBackOffset, settings.ZoneHeightOffset),
                HasAnkle = true,
                Ankle = Ankle,
                TargetPosition = Vec3.Zero,
                TargetForward = forward,
                HasAttackerPosition = true,
                AttackerPosition = new Vec3(0f, 0f, -1f),
            };
        }

        [Fact]
        public void A_blunt_contact_of_the_edge_cuts_the_tendon()
        {
            var result = HeelHitClassifier.Classify(BluntOnTheHeelFromBehind(byEdge: true), Settings());
            Assert.Equal(HeelHitRejection.None, result.Rejection);
            Assert.True(result.IsHeelHit);
        }

        [Fact]
        public void A_blunt_contact_of_anything_else_does_not()
        {
            var result = HeelHitClassifier.Classify(BluntOnTheHeelFromBehind(byEdge: false), Settings());
            Assert.Equal(HeelHitRejection.DamageTypeNotAllowed, result.Rejection);
        }

        [Fact]
        public void A_blunt_contact_of_the_edge_still_needs_the_zone_and_the_angle()
        {
            var outside = BluntOnTheHeelFromBehind(byEdge: true);
            outside.ContactPoint = new Vec3(0.1f, 0.6f, 0f);
            Assert.Equal(HeelHitRejection.OutsideHeelZone, HeelHitClassifier.Classify(outside, Settings()).Rejection);

            var frontal = BluntOnTheHeelFromBehind(byEdge: true);
            frontal.AttackerPosition = new Vec3(0f, 0f, 1f);
            Assert.Equal(HeelHitRejection.AttackAngleTooFrontal, HeelHitClassifier.Classify(frontal, Settings()).Rejection);
        }

        [Theory]
        [InlineData(HitDamageType.Slash, false, true)]
        [InlineData(HitDamageType.Pierce, false, true)]
        [InlineData(HitDamageType.Slash, true, true)]
        [InlineData(HitDamageType.Blunt, true, true)]
        [InlineData(HitDamageType.Blunt, false, false)]
        [InlineData(HitDamageType.Other, true, false)]
        [InlineData(HitDamageType.Other, false, false)]
        public void Which_contacts_can_cut(HitDamageType type, bool byEdge, bool allowed)
        {
            Assert.Equal(allowed, DamageTypeFilter.IsAllowed(type, byEdge));
        }

        [Fact]
        public void The_log_line_names_the_weapon_part_when_it_is_known()
        {
            var result = HeelHitClassifier.Classify(BluntOnTheHeelFromBehind(byEdge: true), Settings());
            var entry = new HitLogEntry
            {
                Target = "HumanMale #1", PartName = "LeftFoot", PartType = "LeftFoot", PartSection = "Full",
                DamageType = "Blunt", Damage = 0.22f, WeaponPart = "Blade (edge)", Result = result, ZoneRadius = 0.08f, MaxHitAngle = 110f,
            };
            Assert.Contains(" | damage=Blunt 0.22 by Blade (edge) | ", HitLogFormatter.Format(entry));
            entry.WeaponPart = null;
            Assert.Contains(" | damage=Blunt 0.22 | ", HitLogFormatter.Format(entry));
        }
    }
}
