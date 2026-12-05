using MultiplayerARPG;
using MultiplayerARPG.GameData.Model.Playables;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace OpenMMORPG.Tests
{
    /// <summary>
    /// A character's action animation (an attack, a skill, being hit, picking something up) is played
    /// by a mixer with one clip, made for that action and destroyed when the next one starts or the
    /// action ends. Destroying a playable does not destroy its inputs, so destroying the mixer alone
    /// leaves the clip in the character's graph, where nothing can reach it: a character which fights
    /// for hours keeps one for every action it ever played, until it is destroyed itself.
    /// </summary>
    [Category(TestCategories.Logic)]
    public class ActionAnimationPlayableTests : KitTestFixture
    {
        private PlayableGraph _graph;
        private AnimationPlayableBehaviour _behaviour;
        private AnimationClip _clip;
        private ActionState _attack;

        [SetUp]
        public void SetUp()
        {
            // Awake never runs in edit mode, so the model makes no graph of its own
            PlayableCharacterModel model = Objects.NewGameObject("Model").AddComponent<PlayableCharacterModel>();
            _graph = PlayableGraph.Create(nameof(ActionAnimationPlayableTests));
            _behaviour = ScriptPlayable<AnimationPlayableBehaviour>.Create(_graph, 1).GetBehaviour();
            TestReflection.SetProperty(_behaviour, "CharacterModel", model);
            _clip = new AnimationClip();
            _attack = new ActionState() { clip = _clip };
        }

        [TearDown]
        public void TearDown()
        {
            if (_graph.IsValid())
                _graph.Destroy();
            Object.DestroyImmediate(_clip);
        }

        [Test]
        public void PlayingActionAfterActionLeavesNoClipBehind()
        {
            _behaviour.PlayAction(_attack, 1f, 0f);
            int playablesWithOneAction = _graph.GetPlayableCount();

            for (int i = 0; i < 50; ++i)
            {
                _behaviour.PlayAction(_attack, 1f, 0f);
            }

            Assert.That(_graph.GetPlayableCount(), Is.EqualTo(playablesWithOneAction),
                "each action leaves its clip in the graph until the character is destroyed");
        }

        [Test]
        public void AnActionWhichIsRemovedTakesItsClipWithIt()
        {
            int playablesWithoutActions = _graph.GetPlayableCount();
            _behaviour.PlayAction(_attack, 1f, 0f);
            Assert.That(_graph.GetPlayableCount(), Is.EqualTo(playablesWithoutActions + 2), "a mixer and its clip");

            _behaviour.ClearActionsFromMixer();

            Assert.That(_graph.GetPlayableCount(), Is.EqualTo(playablesWithoutActions));
        }

        [Test]
        public void ActionsOnTwoLayersEachKeepOnlyTheirOwnClip()
        {
            int playablesWithoutActions = _graph.GetPlayableCount();

            for (int i = 0; i < 10; ++i)
            {
                _behaviour.PlayAction(0, _attack, 1f, 0f);
                _behaviour.PlayAction(1, _attack, 1f, 0f);
            }

            Assert.That(_graph.GetPlayableCount(), Is.EqualTo(playablesWithoutActions + 4), "a mixer and a clip for each layer");
        }

        [Test]
        public void TheActionWhichIsPlayingStillHasItsClip()
        {
            _behaviour.PlayAction(_attack, 1f, 0f);
            _behaviour.PlayAction(_attack, 1f, 0f);

            // The third layer is the first action layer
            Playable mixer = _behaviour.LayerMixer.GetInput(2);
            Assert.That(mixer.IsValid());
            Assert.That(mixer.GetInputCount(), Is.EqualTo(1));
            Assert.That(((AnimationClipPlayable)mixer.GetInput(0)).GetAnimationClip(), Is.SameAs(_clip));
        }
    }
}
