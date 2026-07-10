using UnityEngine;
using UnityEngine.SceneManagement;
using CapySwarm.UI;

namespace CapySwarm.Game
{
    [DisallowMultipleComponent]
    public sealed class BootstrapLoader : MonoBehaviour
    {
        [SerializeField] private string _nextSceneName = SceneNames.MainMenu;
        [SerializeField] private bool _loadOnStart = true;

        private void Start()
        {
            if (_loadOnStart)
                LoadNextScene();
        }

        public void LoadNextScene()
        {
            SceneManager.LoadScene(_nextSceneName, LoadSceneMode.Single);
        }
    }
}
