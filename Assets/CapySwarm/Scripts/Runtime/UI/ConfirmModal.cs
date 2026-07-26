using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CapySwarm.Services;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class ConfirmModal : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private TextMeshProUGUI _titleLabel;
        [SerializeField] private TextMeshProUGUI _bodyLabel;
        [SerializeField] private Button _confirmButton;
        [SerializeField] private TextMeshProUGUI _confirmButtonLabel;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private TextMeshProUGUI _cancelButtonLabel;

        public event Action Confirmed;

        public event Action Cancelled;

        private void Awake()
        {
            if (_confirmButton != null) _confirmButton.onClick.AddListener(OnConfirmPressed);
            if (_cancelButton != null) _cancelButton.onClick.AddListener(OnCancelPressed);
        }

        private void OnDestroy()
        {
            if (_confirmButton != null) _confirmButton.onClick.RemoveListener(OnConfirmPressed);
            if (_cancelButton != null) _cancelButton.onClick.RemoveListener(OnCancelPressed);
        }

        public void Setup(string title, string body, string confirmText = "Confirm", string cancelText = "Cancel")
        {
            if (_titleLabel != null) _titleLabel.text = title;
            if (_bodyLabel != null) _bodyLabel.text = body;
            if (_confirmButtonLabel != null) _confirmButtonLabel.text = confirmText;
            if (_cancelButtonLabel != null) _cancelButtonLabel.text = cancelText;
        }

        /// <summary>Moves keyboard/gamepad focus into the modal after its caller finishes setup.</summary>
        public void SelectDefaultAction() => SelectDefaultAction(EventSystem.current);

        internal void SelectDefaultAction(EventSystem eventSystem)
        {
            if (eventSystem != null && _confirmButton != null &&
                _confirmButton.isActiveAndEnabled && _confirmButton.IsInteractable())
            {
                eventSystem.SetSelectedGameObject(_confirmButton.gameObject);
            }
        }

        private void OnConfirmPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            Confirmed?.Invoke();
            Close();
        }

        private void OnCancelPressed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(SFX.ButtonClick);
            Cancelled?.Invoke();
            Close();
        }

        private void Close()
        {
            // Application.isPlaying guard (mirrors GlobalState/AudioManager/SceneTransition/
            // SettingsModal): Destroy() is deferred and only reliable in real Play Mode; an EditMode
            // test that instantiates this modal directly (no scene load) needs DestroyImmediate.
            if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }
    }
}
