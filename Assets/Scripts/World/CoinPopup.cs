using UnityEngine;
using UnityEngine.Pool;

namespace BotanicalGarden.World
{
    /// <summary>
    /// Satıştan sonra müşterinin üstünde yükselen "+25" coin yazısı.
    /// Hocanın PooledBullet'ı gibi: Destroy yerine kendini havuza geri verir (pool.Release).
    /// </summary>
    public class CoinPopup : MonoBehaviour
    {
        public TextMesh text;
        public SpriteRenderer icon;
        public float lifetime = 1.2f;
        public float riseSpeed = 0.8f;

        IObjectPool<CoinPopup> _pool;
        Transform _tr;      // cached transform (hocanın Profiler örneğindeki gibi)
        float _age;
        float _scale = 1f;
        Color _color = Color.white;

        public void SetPool(IObjectPool<CoinPopup> pool) => _pool = pool;

        void Awake() { _tr = transform; }

        public void Show(Vector3 position, int amount, Sprite coin, float scale)
        {
            _tr.position = position;
            _tr.localScale = Vector3.one * scale;
            _scale = scale;
            _age = 0f;
            if (text) { text.text = "+" + amount; text.color = _color = new Color(1f, 0.86f, 0.25f, 1f); }
            if (icon) { icon.sprite = coin; icon.enabled = coin != null; icon.color = Color.white; }
        }

        void Update()
        {
            _age += Time.deltaTime;
            _tr.position += Vector3.up * (riseSpeed * _scale * Time.deltaTime);
            float a = 1f - Mathf.Clamp01((_age - lifetime * 0.5f) / (lifetime * 0.5f));
            _color.a = a;
            if (text) text.color = _color;
            if (icon) icon.color = new Color(1f, 1f, 1f, a);
            if (_age >= lifetime)
            {
                if (_pool != null) _pool.Release(this);
                else Destroy(gameObject);
            }
        }
    }
}
