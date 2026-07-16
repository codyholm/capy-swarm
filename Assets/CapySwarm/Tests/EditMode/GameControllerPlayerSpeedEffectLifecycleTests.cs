namespace CapySwarm.Tests
{
    using System;
    using System.Reflection;
    using System.Text.RegularExpressions;
    using CapySwarm.Game;
    using CapySwarm.Game.Orchestrators;
    using CapySwarm.Types;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.TestTools;

    [TestFixture]
    public sealed class GameControllerPlayerSpeedEffectLifecycleTests
    {
        private GameObject _controllerObject;
        private GameController _controller;
        private GameObject _playerHerdObject;
        private HerdView _playerHerd;
        private GameContext _ctx;

        [SetUp]
        public void SetUp()
        {
            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _controllerObject = new GameObject("PlayerSpeedEffectLifecycleController");
            _controller = _controllerObject.AddComponent<GameController>();
            RoundFlowOrchestrator roundFlow = GetPrivateField<RoundFlowOrchestrator>(_controller, "_roundFlow");
            if (GetRoundEndedHandlerCount(roundFlow) == 0)
                InvokePrivateLifecycle(_controller, "Awake");
            Assert.AreEqual(1, GetRoundEndedHandlerCount(roundFlow),
                "Awake must leave exactly one named handler regardless of headless EditMode behavior.");

            _playerHerdObject = new GameObject("ExternalPlayerHerd");
            _playerHerd = _playerHerdObject.AddComponent<HerdView>();
            _playerHerd.SetMoveSpeedPx(100f);

            _ctx = new GameContext
            {
                State = new RoundState
                {
                    ArenaId = ArenaId.Mall,
                    Mode = GameMode.Endless,
                    MaxHerdSize = 5,
                },
                PlayerHerd = _playerHerd,
            };

            _controller.Abilities.BuildFor(_ctx, new CollisionsOrchestrator());
            SetPrivateField(_controller, "_ctx", _ctx);
        }

        [TearDown]
        public void TearDown()
        {
            if (_controllerObject != null)
                UnityEngine.Object.DestroyImmediate(_controllerObject);

            var effectsContainer = GameObject.Find("AbilityEffects");
            if (effectsContainer != null)
                UnityEngine.Object.DestroyImmediate(effectsContainer);

            if (_playerHerdObject != null)
                UnityEngine.Object.DestroyImmediate(_playerHerdObject);

            if (GlobalState.Instance != null)
                UnityEngine.Object.DestroyImmediate(GlobalState.Instance.gameObject);
            GlobalState.ResetForTests();

            _controllerObject = null;
            _controller = null;
            _playerHerdObject = null;
            _playerHerd = null;
            _ctx = null;
        }

        [Test]
        public void RoundEnded_ResetsPlayerSpeedSynchronouslyBeforeAnotherAbilitiesTick()
        {
            RoundFlowOrchestrator roundFlow = GetPrivateField<RoundFlowOrchestrator>(_controller, "_roundFlow");
            Assert.AreEqual(1, GetRoundEndedHandlerCount(roundFlow),
                "Awake must subscribe the controller's named round-end handler exactly once.");
            ActivatePlayerSpeedEffect();

            LogAssert.Expect(LogType.Warning, "[RoundFlow] No GlobalState — round results not persisted");
            LogAssert.Expect(LogType.Log, new Regex(@"^\[RoundFlow\] Game Over"));

            roundFlow.EndRound(_ctx);

            Assert.AreEqual(100f, _playerHerd.EffectiveMoveSpeedPx,
                "The synchronous RoundEnded event must restore baseline before another abilities tick.");
        }

        [Test]
        public void OnDestroy_ResetsExternalLiveHerdAndUnsubscribesRoundEnded()
        {
            RoundFlowOrchestrator roundFlow = GetPrivateField<RoundFlowOrchestrator>(_controller, "_roundFlow");
            Assert.AreEqual(1, GetRoundEndedHandlerCount(roundFlow));
            ActivatePlayerSpeedEffect();

            InvokePrivateLifecycle(_controller, "OnDestroy");

            Assert.AreEqual(100f, _playerHerd.EffectiveMoveSpeedPx,
                "OnDestroy must normalize a reused herd that remains alive.");
            Assert.AreEqual(0, GetRoundEndedHandlerCount(roundFlow),
                "OnDestroy must remove the controller's round-end subscription.");

            UnityEngine.Object.DestroyImmediate(_controllerObject);
            _controllerObject = null;
            _controller = null;
        }

        private void ActivatePlayerSpeedEffect()
        {
            _ctx.Abilities.EffectContext.GrantTimedPlayerSpeedBuff(AbilityId.HerdRoar, 1.4f, 2f);
            _controller.Abilities.Tick(_ctx, 0f);
            Assert.AreEqual(140f, _playerHerd.EffectiveMoveSpeedPx,
                "Precondition: the external herd must have an applied speed effect.");
        }

        private static int GetRoundEndedHandlerCount(RoundFlowOrchestrator roundFlow)
        {
            FieldInfo field = typeof(RoundFlowOrchestrator).GetField(
                "RoundEnded",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);

            var handlers = (Delegate)field.GetValue(roundFlow);
            return handlers?.GetInvocationList().Length ?? 0;
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return (T)field.GetValue(target);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            field.SetValue(target, value);
        }

        private static void InvokePrivateLifecycle(GameController controller, string methodName)
        {
            MethodInfo method = typeof(GameController).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            method.Invoke(controller, null);
        }
    }
}
