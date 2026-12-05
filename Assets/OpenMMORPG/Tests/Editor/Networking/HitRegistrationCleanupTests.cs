using System.Collections.Generic;
using MultiplayerARPG;
using NUnit.Framework;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// The default hit registration keeps up to sixteen validations per attacker, keyed by object
    /// id. Object ids are never handed out twice, so an attacker that leaves the network has to
    /// take its validations with it: nothing else would ever remove them, and each one holds the
    /// attacker itself.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class HitRegistrationCleanupTests : KitTestFixture
    {
        private DefaultHitRegistrationManager _manager;

        [SetUp]
        public void SetUp()
        {
            _manager = Objects.NewGameObject("HitRegistration").AddComponent<DefaultHitRegistrationManager>();
            _manager.ClearData();
        }

        [TearDown]
        public void TearDown()
        {
            _manager.ClearData();
        }

        private PlayerCharacterEntity Attacker(uint objectId)
        {
            PlayerCharacterEntity attacker = TestCombatants.Create<PlayerCharacterEntity>(Objects);
            TestCombatants.SetObjectId(attacker, objectId);
            return attacker;
        }

        private void Attack(BaseGameEntity attacker, int simulateSeed)
        {
            _manager.PrepareHitRegValidation(attacker, simulateSeed, new[] { 0f }, 0, null,
                new List<DamageElementMinMaxFloatAmounts>(), WeaponHandlingState.None, default, null, 0);
        }

        private static int StoredValidations()
        {
            return TestReflection.GetStaticField<Dictionary<string, HitValidateData>>(
                typeof(DefaultHitRegistrationManager), "s_validatingHits").Count;
        }

        private static int TrackedAttackers()
        {
            return TestReflection.GetStaticField<Dictionary<uint, Queue<string>>>(
                typeof(DefaultHitRegistrationManager), "s_removingQueues").Count;
        }

        [Test]
        public void ADespawnedAttackerLeavesNothingBehind()
        {
            PlayerCharacterEntity attacker = Attacker(7);
            Attack(attacker, 1);
            Attack(attacker, 2);
            Assert.That(_manager.GetHitValidateData(attacker, 1), Is.Not.Null);

            attacker.OnNetworkDestroy(0);

            Assert.That(_manager.GetHitValidateData(attacker, 1), Is.Null);
            Assert.That(_manager.GetHitValidateData(attacker, 2), Is.Null);
            Assert.That(StoredValidations(), Is.EqualTo(0));
            Assert.That(TrackedAttackers(), Is.EqualTo(0));
        }

        [Test]
        public void TheOtherAttackersKeepTheirValidations()
        {
            PlayerCharacterEntity leaving = Attacker(7);
            PlayerCharacterEntity staying = Attacker(8);
            Attack(leaving, 1);
            Attack(staying, 1);

            leaving.OnNetworkDestroy(0);

            Assert.That(_manager.GetHitValidateData(staying, 1), Is.Not.Null);
            Assert.That(StoredValidations(), Is.EqualTo(1));
            Assert.That(TrackedAttackers(), Is.EqualTo(1));
        }

        [Test]
        public void AnAttackerThatSpawnsAgainIsCleanedUpAgain()
        {
            // A scene monster respawns in place under the same object id
            PlayerCharacterEntity attacker = Attacker(7);
            Attack(attacker, 1);
            attacker.OnNetworkDestroy(0);

            Attack(attacker, 2);
            Assert.That(_manager.GetHitValidateData(attacker, 2), Is.Not.Null);
            attacker.OnNetworkDestroy(0);

            Assert.That(StoredValidations(), Is.EqualTo(0));
            Assert.That(TrackedAttackers(), Is.EqualTo(0));
        }

        [Test]
        public void ClearingTheDataLetsGoOfTheAttackers()
        {
            // Object ids start over with the next server session; an entity left from the old
            // one must not take a new attacker's validations with it when it finally despawns
            PlayerCharacterEntity old = Attacker(7);
            Attack(old, 1);
            _manager.ClearData();
            PlayerCharacterEntity current = Attacker(7);
            Attack(current, 1);

            old.OnNetworkDestroy(0);

            Assert.That(_manager.GetHitValidateData(current, 1), Is.Not.Null);
        }
    }
}
