using UnityEngine;

namespace WW3D
{
    public class Unit : MonoBehaviour
    {
        public UnitType Type { get; private set; }
        public int Tier { get; private set; }

        float range, cooldown, timer;

        public static Unit Create(Transform parent, UnitType type, int tier, Vector3 pos)
        {
            var go = new GameObject($"Unit_{type}_{tier}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            float s = 0.75f + 0.08f * tier;
            go.transform.localScale = new Vector3(s, s, 1);
            SpriteFactory.Create("Frame", go.transform, SpriteFactory.Square, GameConfig.TierColors[tier], 2,
                Vector3.zero, Vector3.one);
            SpriteFactory.Create("Body", go.transform, SpriteFactory.Square, GameConfig.Units[(int)type].color, 3,
                Vector3.zero, new Vector3(0.78f, 0.78f, 1));

            var u = go.AddComponent<Unit>();
            u.Type = type;
            u.Tier = tier;
            u.range = GameConfig.Range(type, tier);
            u.cooldown = GameConfig.Cooldown(type, tier);
            u.timer = Random.Range(0f, u.cooldown); // desync volleys
            return u;
        }

        void Update()
        {
            if (!GameManager.I.Playing) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            var target = GameManager.I.FindTarget(transform.position, range);
            if (target == null) { timer = 0f; return; }
            GameManager.I.Fire(this, target);
            timer = cooldown;
        }
    }
}
