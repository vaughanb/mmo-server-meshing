using System.Collections.Generic;
using MultiplayerARPG;
using NUnit.Framework;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A character keeps a record of the damage each attacker has done to it, and each record holds
    /// its attacker. Only the character's death and despawning clear them, so a character which is
    /// hit but not killed has to let go of the attackers which have left the game: a player who
    /// fights for hours would otherwise keep every monster which ever hit it.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class ReceivedDamageRecordTests : KitTestFixture
    {
        private PlayerCharacterEntity _victim;

        [SetUp]
        public void SetUp()
        {
            _victim = TestCombatants.Create<PlayerCharacterEntity>(Objects);
        }

        private PlayerCharacterEntity Attacker()
        {
            return TestCombatants.Create<PlayerCharacterEntity>(Objects);
        }

        private static EntityInfo Info(string id, BaseCharacterEntity entity)
        {
            return new EntityInfo().SetEntityInfo(EntityTypes.Monster, 0, id, string.Empty, 0, 0, 0, 0, false, entity, null);
        }

        private List<string> RecordedAttackers()
        {
            List<ReceivedDamageRecord> records = new List<ReceivedDamageRecord>();
            _victim.GetReceivedDamageRecords(records);
            List<string> ids = new List<string>();
            foreach (ReceivedDamageRecord record in records)
            {
                ids.Add(record.Instigator.Id);
            }
            ids.Sort();
            return ids;
        }

        [Test]
        public void AnAttackerWhichHasLeftIsForgottenWhenANewOneAttacks()
        {
            PlayerCharacterEntity first = Attacker();
            _victim.RecordRecivingDamage(Info("wolf_1", first), 1);
            Object.DestroyImmediate(first.gameObject);

            _victim.RecordRecivingDamage(Info("wolf_2", Attacker()), 1);

            Assert.That(RecordedAttackers(), Is.EqualTo(new[] { "wolf_2" }));
        }

        [Test]
        public void AttackersStillInTheGameKeepTheirRecords()
        {
            _victim.RecordRecivingDamage(Info("wolf_1", Attacker()), 1);
            _victim.RecordRecivingDamage(Info("wolf_2", Attacker()), 1);
            _victim.RecordRecivingDamage(Info("wolf_3", Attacker()), 1);

            Assert.That(RecordedAttackers(), Is.EqualTo(new[] { "wolf_1", "wolf_2", "wolf_3" }));
        }

        [Test]
        public void ManyAttackersWhichLeftLeaveNothingBehind()
        {
            for (int i = 0; i < 50; ++i)
            {
                PlayerCharacterEntity attacker = Attacker();
                _victim.RecordRecivingDamage(Info("wolf_" + i, attacker), 1);
                Object.DestroyImmediate(attacker.gameObject);
            }

            // Only the last one has not yet been looked at
            Assert.That(RecordedAttackers(), Is.EqualTo(new[] { "wolf_49" }));
        }

        [Test]
        public void AnAttackerWhichAttacksAgainAddsToItsRecord()
        {
            EntityInfo attacker = Info("wolf_1", Attacker());
            TestReflection.SetField(_victim, "_beforeDamageReceivedHp", 100);
            _victim.RecordRecivingDamage(attacker, 3);
            _victim.RecordRecivingDamage(attacker, 4);

            List<ReceivedDamageRecord> records = new List<ReceivedDamageRecord>();
            _victim.GetReceivedDamageRecords(records);
            Assert.That(records.Count, Is.EqualTo(1));
            Assert.That(records[0].Damage, Is.EqualTo(7));
        }
    }
}
