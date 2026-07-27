using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CapySwarm.UI
{
    /// <summary>
    /// Structural sibling component <c>Editor.Build.SettingsModalPrefabBuilder</c> attaches directly
    /// to the joystick-size <see cref="UnityEngine.UI.Slider"/> GameObject (same "builder wires
    /// structure, the MonoBehaviour only wires listeners" split every other screen follows) —
    /// Slider has no built-in "drag ended" event, and Unity dispatches <c>PointerUp</c> to whichever
    /// GameObject captured the initiating <c>PointerDown</c> regardless of where the pointer currently
    /// sits, so this fires correctly even if the drag ends off the slider's rect. <see cref="SettingsModal"/>
    /// subscribes to <see cref="Released"/> to commit the joystick size exactly once per release
    /// instead of once per drag tick (see that class's doc for the fsync-storm this fixes).
    ///
    /// OWN FILE, not nested inside <see cref="SettingsModal"/> — a real bug caught by
    /// <c>SettingsModalPrefabTests</c>: a MonoBehaviour defined as a secondary type inside a .cs file
    /// named after a DIFFERENT class serialized with a null <c>m_Script</c> reference
    /// (<c>PrefabUtility.SaveAsPrefabAsset</c> wrote it as a silently-dropped/missing-script component)
    /// the moment it went through a real save-to-disk round trip in this batchmode environment —
    /// invisible at the point <c>AddComponent</c> was called (that only needs the live CLR type), only
    /// surfacing once the SAVED asset was reloaded and inspected. Matching this codebase's established
    /// one-MonoBehaviour-per-file convention (every other component here follows it) avoids the issue
    /// entirely.
    /// </summary>
    public sealed class SliderReleaseRelay : MonoBehaviour, IPointerUpHandler
    {
        public event Action Released;

        public void OnPointerUp(PointerEventData eventData) => Released?.Invoke();
    }
}
