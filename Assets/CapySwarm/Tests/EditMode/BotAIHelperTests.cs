namespace CapySwarm.Tests
{
    using System.Collections.Generic;
    using UnityEngine;
    using CapySwarm.Game;
    using CapySwarm.Types;
    using static CapySwarm.Testing.Assertions;
    using TestSuite = NUnit.Framework.TestFixtureAttribute;
    using TestCase = NUnit.Framework.TestCaseAttribute;
    using Random = System.Random;

    [TestSuite]
    public class BotAIHelperTests
    {
        private sealed class ConstantRandom : Random
        {
            private readonly double _value;

            public ConstantRandom(double value) => _value = value;

            protected override double Sample() => _value;
        }

        [TestCase]
        public void ChooseDirection_PlayerBiggerAndClose_FleesFromPlayer()
        {
            var dir = BotAIHelper.ChooseDirection(
                botPos: new Vector2(0, 0),
                botSize: 5,
                playerPos: new Vector2(10, 0),
                playerSize: 10,
                foodPositions: new List<Vector2>(),
                otherBots: new List<(Vector2 pos, int size)>(),
                currentDirection: Vector2.zero,
                mode: GameMode.Arcade,
                pressureLevel: 0
            );

            AssertFloat(dir.x).IsEqual(-1.0f);
            AssertFloat(dir.y).IsEqual(0.0f);
        }

        [TestCase]
        public void ChooseDirection_BiggerBotClose_FleesFromOtherBot()
        {
            var dir = BotAIHelper.ChooseDirection(
                botPos: new Vector2(0, 0),
                botSize: 5,
                playerPos: new Vector2(1000, 0), // far away to avoid chase logic
                playerSize: 1,
                foodPositions: new List<Vector2>(),
                otherBots: new List<(Vector2 pos, int size)>
                {
                    (new Vector2(0, 10), 10)
                },
                currentDirection: Vector2.zero,
                mode: GameMode.Arcade,
                pressureLevel: 0
            );

            AssertFloat(dir.x).IsEqual(0.0f);
            AssertFloat(dir.y).IsEqual(-1.0f);
        }

        [TestCase]
        public void ChooseDirection_FoodInRange_SeeksNearestFood()
        {
            var dir = BotAIHelper.ChooseDirection(
                botPos: new Vector2(0, 0),
                botSize: 5,
                playerPos: new Vector2(1000, 0), // far away to avoid chase logic
                playerSize: 1,
                foodPositions: new List<Vector2> { new Vector2(20, 0), new Vector2(10, 0) },
                otherBots: new List<(Vector2 pos, int size)>(),
                currentDirection: Vector2.zero,
                mode: GameMode.Arcade,
                pressureLevel: 0
            );

            AssertFloat(dir.x).IsEqual(1.0f);
            AssertFloat(dir.y).IsEqual(0.0f);
        }

        [TestCase]
        public void ChooseDirection_Arcade_PlayerSmallerAndFoodInRange_StillSeeksFood()
        {
            // Arcade behavior: food seeking happens before chasing a smaller player.
            var dir = BotAIHelper.ChooseDirection(
                botPos: new Vector2(0, 0),
                botSize: 10,
                playerPos: new Vector2(10, 0),
                playerSize: 5,
                foodPositions: new List<Vector2> { new Vector2(-10, 0) },
                otherBots: new List<(Vector2 pos, int size)>(),
                currentDirection: Vector2.zero,
                mode: GameMode.Arcade,
                pressureLevel: 0
            );

            AssertFloat(dir.x).IsEqual(-1.0f);
            AssertFloat(dir.y).IsEqual(0.0f);
        }

        [TestCase]
        public void ChooseDirection_PlayerSmallerAndClose_ChasesPlayer()
        {
            var dir = BotAIHelper.ChooseDirection(
                botPos: new Vector2(0, 0),
                botSize: 10,
                playerPos: new Vector2(10, 0),
                playerSize: 5,
                foodPositions: new List<Vector2>(),
                otherBots: new List<(Vector2 pos, int size)>(),
                currentDirection: Vector2.zero,
                mode: GameMode.Arcade,
                pressureLevel: 0
            );

            AssertFloat(dir.x).IsEqual(1.0f);
            AssertFloat(dir.y).IsEqual(0.0f);
        }

        [TestCase]
        public void ChooseDirection_Battle_PlayerSmallerAndFoodInRange_ChasesPlayerNotFood()
        {
            // Battle (Endless) behavior: chasing smaller targets happens before seeking food.
            var dir = BotAIHelper.ChooseDirection(
                botPos: new Vector2(0, 0),
                botSize: 10,
                playerPos: new Vector2(10, 0),
                playerSize: 5,
                foodPositions: new List<Vector2> { new Vector2(-10, 0) },
                otherBots: new List<(Vector2 pos, int size)>(),
                currentDirection: Vector2.zero,
                mode: GameMode.Endless,
                pressureLevel: 0
            );

            AssertFloat(dir.x).IsEqual(1.0f);
            AssertFloat(dir.y).IsEqual(0.0f);
        }

        [TestCase]
        public void ChooseDirection_Battle_SmallerBotInRangeAndFoodInRange_ChasesSmallerBotNotFood()
        {
            var dir = BotAIHelper.ChooseDirection(
                botPos: new Vector2(0, 0),
                botSize: 10,
                playerPos: new Vector2(1000, 0), // far away to avoid player chase
                playerSize: 100,
                foodPositions: new List<Vector2> { new Vector2(-10, 0) },
                otherBots: new List<(Vector2 pos, int size)>
                {
                    (new Vector2(10, 0), 3)
                },
                currentDirection: Vector2.zero,
                mode: GameMode.Endless,
                pressureLevel: 0
            );

            AssertFloat(dir.x).IsEqual(1.0f);
            AssertFloat(dir.y).IsEqual(0.0f);
        }

        [TestCase]
        public void ChooseDirection_Battle_ChaseRangeScalesWithPressure()
        {
            float flee = GameConstants.BotFleeDistance;
            var botPos = new Vector2(0, 0);
            var playerPos = new Vector2(flee * 2.0f, 0); // outside base chase range (1.5*flee) but within scaled range at higher pressure

            var dirPressure0 = BotAIHelper.ChooseDirection(
                botPos: botPos,
                botSize: 10,
                playerPos: playerPos,
                playerSize: 5,
                foodPositions: new List<Vector2>(),
                otherBots: new List<(Vector2 pos, int size)>(),
                currentDirection: new Vector2(0, 1),
                mode: GameMode.Endless,
                pressureLevel: 0,
                rng: new ConstantRandom(0.99)
            );

            // Not chasing at pressure 0, so keep currentDirection.
            AssertFloat(dirPressure0.x).IsEqual(0.0f);
            AssertFloat(dirPressure0.y).IsEqual(1.0f);

            var dirPressure5 = BotAIHelper.ChooseDirection(
                botPos: botPos,
                botSize: 10,
                playerPos: playerPos,
                playerSize: 5,
                foodPositions: new List<Vector2>(),
                otherBots: new List<(Vector2 pos, int size)>(),
                currentDirection: new Vector2(0, 1),
                mode: GameMode.Endless,
                pressureLevel: 5,
                rng: new ConstantRandom(0.99)
            );

            AssertFloat(dirPressure5.x).IsEqual(1.0f);
            AssertFloat(dirPressure5.y).IsEqual(0.0f);
        }

        [TestCase]
        public void ChooseDirection_Battle_WanderIsLessRandomThanArcade()
        {
            // With a fixed RNG producing 0.03:
            // - Arcade: 0.03 < 0.04 (wander change chance) => direction changes
            // - Battle: 0.03 > ~0.02 (battle wander chance) => direction stays
            var rng = new ConstantRandom(0.03);

            var dirArcade = BotAIHelper.ChooseDirection(
                botPos: new Vector2(0, 0),
                botSize: 10,
                playerPos: new Vector2(1000, 0),
                playerSize: 1,
                foodPositions: new List<Vector2>(),
                otherBots: new List<(Vector2 pos, int size)>(),
                currentDirection: new Vector2(0, 1),
                mode: GameMode.Arcade,
                pressureLevel: 0,
                rng: rng
            );

            AssertFloat(dirArcade.x).IsGreater(0.9f);
            AssertFloat(dirArcade.y).IsLess(0.9f);

            var dirBattle = BotAIHelper.ChooseDirection(
                botPos: new Vector2(0, 0),
                botSize: 10,
                playerPos: new Vector2(1000, 0),
                playerSize: 1,
                foodPositions: new List<Vector2>(),
                otherBots: new List<(Vector2 pos, int size)>(),
                currentDirection: new Vector2(0, 1),
                mode: GameMode.Endless,
                pressureLevel: 0,
                rng: rng
            );

            AssertFloat(dirBattle.x).IsEqual(0.0f);
            AssertFloat(dirBattle.y).IsEqual(1.0f);
        }
    }
}
