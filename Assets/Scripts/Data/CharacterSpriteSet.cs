using UnityEngine;

namespace BotanicalGarden.Data
{
    /// <summary>Walk-cycle frames cut (non-destructively, via import slicing) from a provided character sheet.</summary>
    [CreateAssetMenu(menuName = "Botanical Garden/Character Sprites", fileName = "Chars_")]
    public class CharacterSpriteSet : ScriptableObject
    {
        public Sprite[] down;
        public Sprite[] up;
        public Sprite[] left;
        public Sprite[] right;
        public float framesPerSecond = 10f;
    }
}
