using UnityEngine;

namespace CatacombsDescent
{
    /// <summary>
    /// A flask of lamp oil lying in the catacombs. When the player gets close it
    /// refills the lamp by <see cref="refillAmount"/> and disappears. Bobs and
    /// spins gently so it reads as a collectible. Spawned procedurally by the
    /// PropScatterer.
    /// </summary>
    public sealed class OilPickup : MonoBehaviour
    {
        [Range(0f, 1f)] public float refillAmount = 0.5f;
        public float pickupRadius = 1.8f;
        public float bobHeight = 0.12f;
        public float bobSpeed = 2f;
        public float spinSpeed = 60f;

        Transform _player;
        OilLamp _lamp;
        Vector3 _baseLocalPos;
        float _phase;

        void Start()
        {
            _baseLocalPos = transform.localPosition;
            _phase = Random.value * Mathf.PI * 2f;

            var playerGo = GameObject.FindWithTag("Player");
            if (playerGo == null)
            {
                var cp = FindObjectOfType<CreativePlayer>();
                if (cp != null) playerGo = cp.gameObject;
            }
            if (playerGo != null)
            {
                _player = playerGo.transform;
                _lamp = playerGo.GetComponentInChildren<OilLamp>();
            }
        }

        void Update()
        {
            // Idle bob + spin.
            float bob = Mathf.Sin(Time.time * bobSpeed + _phase) * bobHeight;
            transform.localPosition = _baseLocalPos + Vector3.up * bob;
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

            if (_player == null || _lamp == null) return;
            if ((_player.position - transform.position).sqrMagnitude <= pickupRadius * pickupRadius)
            {
                _lamp.AddOil(refillAmount);
                Destroy(gameObject);
            }
        }
    }
}
