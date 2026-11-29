using UnityEngine;

namespace LiminalEscape
{
    public sealed class MannequinTarget : MonoBehaviour
    {
        public float health = 60f;
        bool dead;
        public bool IsDead => dead;

        public void Hit(float damage, Vector3 direction)
        {
            if (dead) return;
            health -= damage;
            if (health > 0f) return;
            dead = true;
            EnemyDeathFx.Spawn(transform.position);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Destroy(gameObject);
        }
    }
}
