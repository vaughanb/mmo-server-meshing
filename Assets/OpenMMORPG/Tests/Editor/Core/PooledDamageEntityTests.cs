using MultiplayerARPG;
using NUnit.Framework;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A missile or a damage area is told who launched it, and goes back to a pool when it is done.
    /// What it was told holds the attacker's entity, so an instance waiting in the pool has to let go
    /// of it: it would otherwise keep the last character which used it, with everything that
    /// character holds, long after that character was destroyed.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class PooledDamageEntityTests : KitTestFixture
    {
        private EntityInfo _attacker;

        [SetUp]
        public void SetUp()
        {
            PlayerCharacterEntity attacker = TestCombatants.Create<PlayerCharacterEntity>(Objects);
            _attacker = new EntityInfo().SetEntityInfo(EntityTypes.Player, 7, "attacker", string.Empty, 0, 0, 0, 0, false, attacker, null);
        }

        /// <summary>An instance which was launched by the attacker. Awake never runs in edit mode.</summary>
        private T Launched<T>() where T : BaseDamageEntity
        {
            T entity = Objects.NewGameObject(typeof(T).Name).AddComponent<T>();
            entity.Setup(_attacker, default, 0, 0, 0, default, null, 1, default);
            Assert.That(Instigator(entity), Is.SameAs(_attacker));
            return entity;
        }

        private static EntityInfo Instigator(BaseDamageEntity entity)
        {
            return TestReflection.GetField<EntityInfo>(entity, "_instigator");
        }

        [Test]
        public void AMissileLetsGoOfItsAttackerWhenItGoesBackToThePool()
        {
            MissileDamageEntity missile = Launched<MissileDamageEntity>();

            missile.OnPushBack();

            Assert.That(Instigator(missile), Is.SameAs(EntityInfo.Empty));
            Assert.That(Instigator(missile).Entity, Is.Null);
        }

        [Test]
        public void ADamageAreaLetsGoOfItsAttackerWhenItGoesBackToThePool()
        {
            // Its own OnPushBack does not go through the base one
            AreaDamageEntity area = Launched<AreaDamageEntity>();

            area.OnPushBack();

            Assert.That(Instigator(area), Is.SameAs(EntityInfo.Empty));
        }

        [Test]
        public void AnInstanceWhichIsLaunchedAgainKnowsItsNewAttacker()
        {
            MissileDamageEntity missile = Launched<MissileDamageEntity>();
            missile.OnPushBack();
            EntityInfo next = new EntityInfo().SetEntityInfo(EntityTypes.Monster, 8, "next", string.Empty, 0, 0, 0, 0, false, null, null);

            missile.Setup(next, default, 0, 0, 0, default, null, 1, default);

            Assert.That(Instigator(missile), Is.SameAs(next));
        }

        [Test]
        public void TheEmptyAttackerHoldsNoEntity()
        {
            // Every pooled instance shares it
            Assert.That(EntityInfo.Empty.Entity, Is.Null);
            Assert.That(EntityInfo.Empty.ObjectId, Is.EqualTo(0u));
        }
    }
}
