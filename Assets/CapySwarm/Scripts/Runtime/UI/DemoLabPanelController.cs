using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapySwarm.Config;
using CapySwarm.Game;
using CapySwarm.Game.Abilities;
using CapySwarm.Types;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class DemoLabPanelController : MonoBehaviour
    {
        private const int MaxEnemySpawnCount = 50;

        [Header("Wiring")]
        [SerializeField] private GameController _controller;
        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private TextMeshProUGUI _abilityLabel;
        [SerializeField] private TextMeshProUGUI _tierLabel;
        [SerializeField] private TextMeshProUGUI _enemyLabel;
        [SerializeField] private TextMeshProUGUI _countLabel;
        [SerializeField] private TextMeshProUGUI _statusLabel;
        [SerializeField] private Button _abilityPrevButton;
        [SerializeField] private Button _abilityNextButton;
        [SerializeField] private Button _tierMinusButton;
        [SerializeField] private Button _tierPlusButton;
        [SerializeField] private Button _enemyPrevButton;
        [SerializeField] private Button _enemyNextButton;
        [SerializeField] private Button _countMinusButton;
        [SerializeField] private Button _countPlusButton;
        [SerializeField] private Button _offerButton;
        [SerializeField] private Button _rerollButton;
        [SerializeField] private Button _grantButton;
        [SerializeField] private Button _upgradeButton;
        [SerializeField] private Button _maxTierButton;
        [SerializeField] private Button _resetCooldownsButton;
        [SerializeField] private Button _spawnSelectedEnemyButton;
        [SerializeField] private Button _spawnAllEnemiesButton;
        [SerializeField] private Button _clearEnemiesButton;
        [SerializeField] private Button _spawnCombatTargetsButton;

        private readonly List<AbilityId> _abilityIds = new List<AbilityId>();
        private readonly List<EnemyType> _enemyTypes = new List<EnemyType>();
        private int _abilityIndex;
        private int _enemyIndex;
        private int _tier = 1;
        private int _count = 1;

        /// <summary>Test/inspection seam, mirrors <see cref="PauseMenu.IsOpen"/>.</summary>
        public bool IsVisible => _panelRoot != null && _panelRoot.activeSelf;

        private void Awake()
        {
            PopulateAbilityIds();
            PopulateEnemyTypes();
            WireButtons(add: true);

            RefreshAbilityLabel();
            RefreshEnemyLabel();
            RefreshCountLabel();
            SetStatusText(null);

            if (_panelRoot != null)
                _panelRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            WireButtons(add: false);
        }

        private void Update()
        {
            bool shouldShow = _controller != null && _controller.ShouldShowDemoLabPanel();
            if (_panelRoot != null)
                _panelRoot.SetActive(shouldShow);

            if (shouldShow)
                UpdateDebugSnapshot(_controller.GetAbilityDebugSnapshot(), _controller.GetBotCount());
        }

        private void WireButtons(bool add)
        {
            Wire(_abilityPrevButton, OnAbilityPrevPressed, add);
            Wire(_abilityNextButton, OnAbilityNextPressed, add);
            Wire(_tierMinusButton, OnTierMinusPressed, add);
            Wire(_tierPlusButton, OnTierPlusPressed, add);
            Wire(_enemyPrevButton, OnEnemyPrevPressed, add);
            Wire(_enemyNextButton, OnEnemyNextPressed, add);
            Wire(_countMinusButton, OnCountMinusPressed, add);
            Wire(_countPlusButton, OnCountPlusPressed, add);
            Wire(_offerButton, OnOfferPressed, add);
            Wire(_rerollButton, OnRerollPressed, add);
            Wire(_grantButton, OnGrantPressed, add);
            Wire(_upgradeButton, OnUpgradePressed, add);
            Wire(_maxTierButton, OnMaxTierPressed, add);
            Wire(_resetCooldownsButton, OnResetCooldownsPressed, add);
            Wire(_spawnSelectedEnemyButton, OnSpawnSelectedEnemyPressed, add);
            Wire(_spawnAllEnemiesButton, OnSpawnAllEnemiesPressed, add);
            Wire(_clearEnemiesButton, OnClearEnemiesPressed, add);
            Wire(_spawnCombatTargetsButton, OnSpawnCombatTargetsPressed, add);
        }

        private static void Wire(Button button, UnityEngine.Events.UnityAction action, bool add)
        {
            if (button == null)
                return;

            if (add)
                button.onClick.AddListener(action);
            else
                button.onClick.RemoveListener(action);
        }

        // ==================== selection state (test/inspection seam) ====================

        public AbilityId GetSelectedAbilityId() => _abilityIds.Count > 0 ? _abilityIds[_abilityIndex] : default;
        public EnemyType GetSelectedEnemyType() => _enemyTypes.Count > 0 ? _enemyTypes[_enemyIndex] : default;
        public int GetSelectedTier() => _tier;
        public int GetSelectedEnemyCount() => _count;

        // Review fix (adversarial-review NIT 8): Update() calls SetStatusText every visible frame; cache
        // the last resolved string so we skip the TMP `.text` reassignment (and its layout re-dirty) when
        // the snapshot is unchanged — mirrors how RollChoices/GetBotSnapshots reuse buffers elsewhere.
        private string _lastStatusText;

        public void SetStatusText(string text)
        {
            if (_statusLabel == null)
                return;

            string resolved = string.IsNullOrWhiteSpace(text) ? "No abilities owned." : text;
            if (resolved == _lastStatusText)
                return;

            _lastStatusText = resolved;
            _statusLabel.text = resolved;
        }

        public void UpdateDebugSnapshot(IReadOnlyList<AbilityDebugSnapshot> snapshots, int enemyCount)
        {
            var lines = new StringBuilder();
            lines.Append($"Enemies: {Mathf.Max(0, enemyCount)}");

            if (snapshots == null || snapshots.Count == 0)
            {
                lines.AppendLine();
                lines.Append("No abilities owned.");
                SetStatusText(lines.ToString());
                return;
            }

            for (int i = 0; i < snapshots.Count; i++)
            {
                AbilityDebugSnapshot snapshot = snapshots[i];
                string name = AbilityCatalog.Definitions.TryGetValue(snapshot.Id, out AbilityDefinition def)
                    ? def.Name
                    : snapshot.Id.ToString();

                lines.AppendLine();
                lines.Append(name);
                lines.Append($" T{snapshot.Tier}/S{snapshot.Stage}");
                lines.Append($" cd:{snapshot.CooldownRemaining:0.0}");
                if (snapshot.ChargeCount > 0 || snapshot.RechargeRemaining > 0f)
                    lines.Append($" ch:{snapshot.ChargeCount} rc:{snapshot.RechargeRemaining:0.0}");
                if (snapshot.ActiveEffectCount > 0)
                    lines.Append($" fx:{snapshot.ActiveEffectCount}");
            }

            SetStatusText(lines.ToString());
        }


        private void PopulateAbilityIds()
        {
            _abilityIds.Clear();

            var definitions = AbilityCatalog.Definitions
                .OrderBy(kv => kv.Value.Category)
                .ThenBy(kv => kv.Value.Name, System.StringComparer.Ordinal)
                .ToArray();

            for (int i = 0; i < definitions.Length; i++)
                _abilityIds.Add(definitions[i].Key);

            _abilityIndex = 0;
        }

        private void PopulateEnemyTypes()
        {
            _enemyTypes.Clear();

            var enemyTypes = EnemyTypes.Configs.Keys
                .OrderBy(type => DemoLabPanelFlow.ToDisplayName(type.ToString()), System.StringComparer.Ordinal)
                .ToArray();

            for (int i = 0; i < enemyTypes.Length; i++)
                _enemyTypes.Add(enemyTypes[i]);

            _enemyIndex = 0;
        }

        // ==================== label refresh ====================

        private void RefreshAbilityLabel()
        {
            if (_abilityIds.Count == 0)
            {
                if (_abilityLabel != null)
                    _abilityLabel.text = "(no abilities)";
                return;
            }

            AbilityId id = GetSelectedAbilityId();
            AbilityCatalog.Definitions.TryGetValue(id, out AbilityDefinition def);

            if (_abilityLabel != null)
                _abilityLabel.text = def?.Name ?? id.ToString();

            _tier = DemoLabPanelFlow.ClampTier(_tier, def?.MaxTier ?? 1);
            RefreshTierLabel();
        }

        private void RefreshTierLabel()
        {
            if (_tierLabel != null)
                _tierLabel.text = $"Tier {_tier}";
        }

        private void RefreshEnemyLabel()
        {
            if (_enemyLabel == null)
                return;

            _enemyLabel.text = _enemyTypes.Count == 0
                ? "(no enemies)"
                : DemoLabPanelFlow.ToDisplayName(GetSelectedEnemyType().ToString());
        }

        private void RefreshCountLabel()
        {
            if (_countLabel != null)
                _countLabel.text = $"x{_count}";
        }

        // ==================== button handlers ====================

        private void OnAbilityPrevPressed()
        {
            _abilityIndex = DemoLabPanelFlow.PrevIndex(_abilityIndex, _abilityIds.Count);
            RefreshAbilityLabel();
        }

        private void OnAbilityNextPressed()
        {
            _abilityIndex = DemoLabPanelFlow.NextIndex(_abilityIndex, _abilityIds.Count);
            RefreshAbilityLabel();
        }

        private void OnTierMinusPressed()
        {
            int maxTier = AbilityCatalog.Definitions.TryGetValue(GetSelectedAbilityId(), out AbilityDefinition def) ? def.MaxTier : 1;
            _tier = DemoLabPanelFlow.ClampTier(_tier - 1, maxTier);
            RefreshTierLabel();
        }

        private void OnTierPlusPressed()
        {
            int maxTier = AbilityCatalog.Definitions.TryGetValue(GetSelectedAbilityId(), out AbilityDefinition def) ? def.MaxTier : 1;
            _tier = DemoLabPanelFlow.ClampTier(_tier + 1, maxTier);
            RefreshTierLabel();
        }

        private void OnEnemyPrevPressed()
        {
            _enemyIndex = DemoLabPanelFlow.PrevIndex(_enemyIndex, _enemyTypes.Count);
            RefreshEnemyLabel();
        }

        private void OnEnemyNextPressed()
        {
            _enemyIndex = DemoLabPanelFlow.NextIndex(_enemyIndex, _enemyTypes.Count);
            RefreshEnemyLabel();
        }

        private void OnCountMinusPressed()
        {
            _count = DemoLabPanelFlow.ClampCount(_count - 1, MaxEnemySpawnCount);
            RefreshCountLabel();
        }

        private void OnCountPlusPressed()
        {
            _count = DemoLabPanelFlow.ClampCount(_count + 1, MaxEnemySpawnCount);
            RefreshCountLabel();
        }

        private void OnOfferPressed() => _controller?.RequestDemoAbilityOffer();

        private void OnRerollPressed()
        {
            AbilityRerollResult result = _controller?.RequestDemoAbilityReroll();
            if (result != null && !result.Success)
                SetStatusText(result.FailureReason);
        }

        private void OnGrantPressed() => _controller?.RequestDemoAbilityGrant(GetSelectedAbilityId(), GetSelectedTier());
        private void OnUpgradePressed() => _controller?.RequestDemoAbilityUpgrade(GetSelectedAbilityId());
        private void OnMaxTierPressed() => _controller?.RequestDemoAbilityMaxTier(GetSelectedAbilityId());
        private void OnResetCooldownsPressed() => _controller?.RequestDemoResetCooldowns();
        private void OnSpawnSelectedEnemyPressed() => _controller?.RequestDemoSpawnEnemy(GetSelectedEnemyType(), GetSelectedEnemyCount());
        private void OnSpawnAllEnemiesPressed() => _controller?.RequestDemoSpawnAllEnemies();
        private void OnClearEnemiesPressed() => _controller?.RequestDemoClearEnemies();
        private void OnSpawnCombatTargetsPressed() => _controller?.RequestDemoSpawnCombatTargets();
    }
}
