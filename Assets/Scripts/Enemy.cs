using UnityEngine;

namespace WW3D
{
    public class Enemy : MonoBehaviour
    {
        public float MaxHp { get; private set; }
        public float Hp { get; private set; }
        public bool Armored { get; private set; }
        public bool Boss { get; private set; }
        /// <summary>Changes on every spawn so projectiles can tell a recycled enemy apart.</summary>
        public int SpawnId { get; private set; }
        public bool Alive => Hp > 0f && gameObject.activeSelf;

        float speed;
        int waypoint;
        SpriteRenderer body;
        Transform hpFill;

        public static Enemy Create(Transform parent)
        {
            var go = new GameObject("Enemy");
            go.transform.SetParent(parent, false);
            var e = go.AddComponent<Enemy>();
            e.body = go.AddComponent<SpriteRenderer>();
            e.body.sprite = SpriteFactory.Circle;
            e.body.sortingOrder = 10;
            SpriteFactory.Create("HpBg", go.transform, SpriteFactory.Square, new Color(0, 0, 0, 0.7f), 11,
                new Vector3(0, 0.75f, 0), new Vector3(1f, 0.14f, 1));
            e.hpFill = SpriteFactory.Create("HpFill", go.transform, SpriteFactory.Square, new Color(0.3f, 1f, 0.3f), 12,
                new Vector3(0, 0.75f, 0), new Vector3(1f, 0.14f, 1)).transform;
            go.SetActive(false);
            return e;
        }

        public void Init(Vector3 start, float hp, float moveSpeed, bool armored, bool boss, int spawnId)
        {
            transform.position = start;
            MaxHp = Hp = hp;
            speed = moveSpeed;
            Armored = armored;
            Boss = boss;
            SpawnId = spawnId;
            waypoint = 1;
            float size = boss ? 1.2f : armored ? 0.7f : 0.5f;
            transform.localScale = new Vector3(size, size, 1);
            body.color = boss ? new Color(0.25f, 0.05f, 0.05f) : armored ? new Color(0.55f, 0.15f, 0.15f) : new Color(0.9f, 0.3f, 0.3f);
            UpdateBar();
            gameObject.SetActive(true);
        }

        void Update()
        {
            if (!GameManager.I.Playing) return;
            var path = GameManager.I.Path;
            Vector3 target = path[waypoint];
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            if ((transform.position - target).sqrMagnitude < 0.0001f)
                waypoint = (waypoint + 1) % path.Length;
        }

        public void TakeDamage(float dmg, bool antiArmor)
        {
            if (!Alive) return;
            if (Armored) dmg *= antiArmor ? 2f : 0.5f;
            Hp -= dmg;
            UpdateBar();
            if (Hp <= 0f) GameManager.I.OnEnemyKilled(this);
        }

        void UpdateBar()
        {
            float r = Mathf.Clamp01(Hp / MaxHp);
            hpFill.localScale = new Vector3(r, 0.14f, 1);
            hpFill.localPosition = new Vector3(-0.5f + 0.5f * r, 0.75f, 0);
        }
    }
}
