using SnakeWarzIO;
using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    [DisallowMultipleComponent]
    public sealed class V5GameHost : MonoBehaviour
    {
        public Button pauseButton;
        public Button resumeButton;
        public Button homeButton;
        public Text modeHeaderLabel;

        private void Start()
        {
            if (pauseButton)
            {
                pauseButton.onClick.RemoveAllListeners();
                pauseButton.onClick.AddListener(() => { if (GameController.instance) GameController.instance.PauseGame(); });
            }
            if (resumeButton)
            {
                resumeButton.onClick.RemoveAllListeners();
                resumeButton.onClick.AddListener(() => { if (GameController.instance) GameController.instance.ResumeGame(); });
            }
            if (homeButton)
            {
                homeButton.onClick.RemoveAllListeners();
                homeButton.onClick.AddListener(() => { if (GameController.instance) GameController.instance.LoadMenu(); });
            }
            if (modeHeaderLabel)
            {
                var mode = V5EconomyStore.IntToMode(Mathf.Clamp(GameController.gameModeID, 0, 4));
                modeHeaderLabel.text = ModeSelectionCatalog.Title(mode);
            }
        }
    }
}
