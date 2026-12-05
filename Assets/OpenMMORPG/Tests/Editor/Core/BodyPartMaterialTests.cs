using MultiplayerARPG;
using NUnit.Framework;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A body part is coloured by giving its renderer a copy of the option's material with the
    /// colour set. Unity does not free a material with the renderer which uses it, so the body
    /// part component has to destroy every copy it makes, or each character which ever entered
    /// the map leaves its copies behind until the server stops. And it must not copy what it
    /// does not change.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class BodyPartMaterialTests : KitTestFixture
    {
        private const string ColorProperty = "_Color";

        private PlayerCharacterBodyPartComponent _bodyPart;
        private Material _optionMaterial;

        [SetUp]
        public void SetUp()
        {
            _bodyPart = Objects.NewGameObject("Character").AddComponent<PlayerCharacterBodyPartComponent>();
            _optionMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
            _optionMaterial.SetColor(ColorProperty, Color.white);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_optionMaterial);
        }

        private Renderer Model(string name)
        {
            return Objects.NewGameObject(name).AddComponent<MeshRenderer>();
        }

        private static PlayerCharacterBodyPartComponent.MaterialPropertiesSetting[] Coloured(Color color)
        {
            return new[]
            {
                new PlayerCharacterBodyPartComponent.MaterialPropertiesSetting()
                {
                    applyMaterialColor = true,
                    materialColorProperty = ColorProperty,
                    materialColor = color,
                },
            };
        }

        private void SetMaterial(Renderer model, PlayerCharacterBodyPartComponent.MaterialPropertiesSetting[] properties)
        {
            TestReflection.Invoke(_bodyPart, "SetMaterial", model.gameObject, Color.white, new[] { _optionMaterial }, properties);
        }

        [Test]
        public void AColouredBodyPartWearsItsOwnCopy()
        {
            Renderer model = Model("Hair");

            SetMaterial(model, Coloured(Color.red));

            Material worn = model.sharedMaterial;
            Assert.That(worn, Is.Not.SameAs(_optionMaterial));
            Assert.That(worn.GetColor(ColorProperty), Is.EqualTo(Color.red));
            Assert.That(_optionMaterial.GetColor(ColorProperty), Is.EqualTo(Color.white), "the option's material is shared by every character");
            Object.DestroyImmediate(worn);
        }

        [Test]
        public void AnUncolouredBodyPartSharesTheOptionsMaterial()
        {
            Renderer model = Model("Hair");

            SetMaterial(model, new PlayerCharacterBodyPartComponent.MaterialPropertiesSetting[0]);

            Assert.That(model.sharedMaterial, Is.SameAs(_optionMaterial));
        }

        [Test]
        public void ColouringAgainDestroysTheEarlierCopy()
        {
            Renderer model = Model("Hair");
            SetMaterial(model, Coloured(Color.red));
            Material first = model.sharedMaterial;

            SetMaterial(model, Coloured(Color.blue));

            Assert.That(first == null, "the first copy is destroyed");
            Assert.That(model.sharedMaterial.GetColor(ColorProperty), Is.EqualTo(Color.blue));
            Object.DestroyImmediate(model.sharedMaterial);
        }

        [Test]
        public void TheCopyOfADestroyedBodyPartIsDestroyedWithTheNextOne()
        {
            Renderer old = Model("Hair");
            SetMaterial(old, Coloured(Color.red));
            Material oldCopy = old.sharedMaterial;
            Object.DestroyImmediate(old.gameObject);
            Assert.That(oldCopy != null, "Unity keeps a material whose renderer is gone");

            Renderer current = Model("Hair");
            SetMaterial(current, Coloured(Color.blue));

            Assert.That(oldCopy == null, "the copy made for the destroyed body part is destroyed");
            Object.DestroyImmediate(current.sharedMaterial);
        }

        [Test]
        public void TheCopiesAreDestroyedWithTheCharacter()
        {
            Renderer model = Model("Hair");
            SetMaterial(model, Coloured(Color.red));
            Material copy = model.sharedMaterial;

            TestReflection.Invoke(_bodyPart, "DestroyOwnMaterials", false);

            Assert.That(copy == null, "the copy is destroyed");
        }
    }
}
