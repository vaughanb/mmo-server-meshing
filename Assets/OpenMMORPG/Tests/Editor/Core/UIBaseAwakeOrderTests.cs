using MultiplayerARPG;
using NUnit.Framework;
using UnityEngine;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A UI that is shown before its own <c>Awake</c> stays shown. Unity doesn't define the order
    /// in which objects that load together get <c>Awake</c>. Unity 6 woke the home screen's
    /// character list before the screen that shows it; Unity 7 wakes the screen first, and the
    /// list, which hides itself on <c>Awake</c>, used to hide straight after being shown. Edit
    /// mode never calls <c>Awake</c>, so these tests call it themselves, in each order.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class UIBaseAwakeOrderTests : KitTestFixture
    {
        private int _shows;
        private int _hides;

        [SetUp]
        public void SetUp()
        {
            _shows = 0;
            _hides = 0;
        }

        private UIBase NewUI(bool switchedOn, bool hideOnAwake = true)
        {
            GameObject gameObject = Objects.NewGameObject("UI");
            gameObject.SetActive(switchedOn);
            UIBase ui = gameObject.AddComponent<UIBase>();
            ui.hideOnAwake = hideOnAwake;
            ui.onShow.AddListener(() => _shows++);
            ui.onHide.AddListener(() => _hides++);
            return ui;
        }

        private static void Awake(UIBase ui)
        {
            TestReflection.Invoke(ui, "Awake");
        }

        [Test]
        public void ShownBeforeItsAwakeStaysShown()
        {
            // Unity 7: the screen's Awake shows the list, then the list's Awake runs.
            UIBase ui = NewUI(switchedOn: true);
            ui.Show();
            Awake(ui);

            Assert.That(ui.IsVisible(), Is.True);
            Assert.That(_shows, Is.EqualTo(1), "show events");
            Assert.That(_hides, Is.EqualTo(0), "hide events");
        }

        [Test]
        public void ShownAfterItsAwakeIsShown()
        {
            // Unity 6: the list's Awake hides it, then the screen's Awake shows it.
            UIBase ui = NewUI(switchedOn: true);
            Awake(ui);
            ui.Show();

            Assert.That(ui.IsVisible(), Is.True);
            Assert.That(_shows, Is.EqualTo(1), "show events");
            Assert.That(_hides, Is.EqualTo(1), "hide events");
        }

        [Test]
        public void ShownWhileItsParentIsOffStaysShownWhenItWakes()
        {
            // Switching it on doesn't run Awake while a parent is off, and edit mode never does,
            // so Awake comes after Show here as it does under a parent that is still off.
            UIBase ui = NewUI(switchedOn: false);
            ui.Show();
            Awake(ui);

            Assert.That(ui.IsVisible(), Is.True);
        }

        [Test]
        public void HiddenAfterBeingShownBeforeItsAwakeHidesOnAwake()
        {
            UIBase ui = NewUI(switchedOn: true);
            ui.Show();
            ui.Hide();
            ui.gameObject.SetActive(true);
            Awake(ui);

            Assert.That(ui.IsVisible(), Is.False);
        }

        [Test]
        public void NothingShowedItSoItHidesOnAwake()
        {
            UIBase ui = NewUI(switchedOn: true);
            Awake(ui);

            Assert.That(ui.IsVisible(), Is.False);
            Assert.That(_hides, Is.EqualTo(1), "hide events");
        }

        [Test]
        public void WithoutHideOnAwakeItStaysShown()
        {
            UIBase ui = NewUI(switchedOn: true, hideOnAwake: false);
            Awake(ui);

            Assert.That(ui.IsVisible(), Is.True);
            Assert.That(_shows, Is.EqualTo(1), "show events");
        }
    }
}
