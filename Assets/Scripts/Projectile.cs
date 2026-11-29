using UnityEngine;

namespace WW3D
{
    public class Projectile : MonoBehaviour
    {
        const float Speed = 18f;

        Enemy target;
        int targetId;
        Vector3 aim;
        float damage, splash;
        bool antiArmor;
        SpriteRenderer sr;

        public static Projectile Create(Transform parent)
        {
            var go = new GameObject("Projectile");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Projectile>();
            p.sr = go.AddComponent<SpriteRenderer>();
            p.sr.sprite = SpriteFactory.Circle;
            p.sr.sortingOrder = 20;
            go.SetActive(false);
            return p;
        }

        public void Init(Vector3 from, Enemy t, float dmg, float splashRadius, bool anti)
        {
            transform.position = from;
            target = t;
            targetId = t.SpawnId;
            aim = t.transform.position;
            damage = dmg;
            splash = splashRadius;
            antiArmor = anti;
            float s = splash > 0 ? 0.3f : 0.15f;
            transform.localScale = new Vector3(s, s, 1);
            sr.color = splash > 0 ? new Color(1f, 0.5f, 0.1f) : anti ? new Color(0.9f, 0.6f, 1f) : new Color(1f, 0.95f, 0.5f);
            gameObject.SetActive(true);
        }

        bool TargetValid => target != null && target.Alive && target.SpawnId == targetId;

        void Update()
        {
            if (!GameManager.I.Playing) return;
            if (TargetValid) aim = target.transform.position;
            transform.position = Vector3.MoveTowards(transform.position, aim, Speed * Time.deltaTime);
            if ((transform.position - aim).sqrMagnitude > 0.01f) return;

            if (splash > 0f) GameManager.I.Splash(aim, splash, damage, antiArmor);
            else if (TargetValid) target.TakeDamage(damage, antiArmor);
            GameManager.I.Release(this);
        }
    }
}
