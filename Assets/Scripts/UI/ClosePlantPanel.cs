using UnityEngine;
using UnityEngine.UI;

namespace BotanicalGarden.UI
{
    public class ClosePlantPanel : MonoBehaviour
    {
        void Awake() => GetComponent<Button>().onClick.AddListener(() => UIManager.Instance.CloseContextPanels());
    }
}
