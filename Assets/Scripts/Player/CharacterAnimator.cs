using BotanicalGarden.Data;
using UnityEngine;
using UnityEngine.AI;

namespace BotanicalGarden.Player
{
    /// <summary>Plays the 4-direction walk frames from a CharacterSpriteSet based on NavMeshAgent velocity.</summary>
    public class CharacterAnimator : MonoBehaviour
    {
        public CharacterSpriteSet sprites;
        public SpriteRenderer body;
        public NavMeshAgent agent;

        Sprite[] _current;
        float _t;

        void Awake()
        {
            if (!body) body = GetComponentInChildren<SpriteRenderer>();
            if (!agent) agent = GetComponent<NavMeshAgent>();
        }

        public void SetSprites(CharacterSpriteSet set)
        {
            sprites = set;
            _current = set != null ? set.down : null;
            if (_current != null && _current.Length > 0) body.sprite = _current[0];
        }

        void Update()
        {
            if (sprites == null || body == null) return;
            Vector2 v = agent != null && agent.enabled ? (Vector2)agent.velocity : Vector2.zero;
            bool moving = v.sqrMagnitude > 0.02f;
            if (moving)
            {
                if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) _current = v.x < 0 ? sprites.left : sprites.right;
                else _current = v.y > 0 ? sprites.up : sprites.down;
            }
            if (_current == null || _current.Length == 0) return;
            if (moving)
            {
                _t += Time.deltaTime * sprites.framesPerSecond;
                body.sprite = _current[(int)_t % _current.Length];
            }
            else
            {
                _t = 0f;
                body.sprite = _current[0];
            }
        }

        public void FaceDown()
        {
            if (sprites != null && sprites.down != null && sprites.down.Length > 0) { _current = sprites.down; body.sprite = _current[0]; }
        }
    }
}
