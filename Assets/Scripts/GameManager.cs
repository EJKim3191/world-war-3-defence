using System.Collections.Generic;
using UnityEngine;

namespace WW3D
{
    /// <summary>
    /// Siege battle prototype: the capital sits in the middle, enemies swarm in from hostile borders.
    /// Summon random units around the capital, merge 3 of a kind into a random unit of the next tier,
    /// and survive every wave. Lose when the capital's HP reaches 0.
    /// </summary>
    /// <summary>Parameters of one conquest battle, built by the campaign map.</summary>
    public class BattleSetup
    {
        public string title = "방어전";
        public int finalWave = GameConfig.FinalWave;
        public float hpMul = 1f;
        public int bonusGold;
        public int seed;
        public Biome biome = Biome.Temperate;
        /// <summary>Directions enemies come from (0 N, 1 E, 2 W, 3 S), in the order they open.</summary>
        public readonly List<int> fronts = new List<int>();
        /// <summary>Who attacks from each front, parallel to <see cref="fronts"/>.</summary>
        public readonly List<string> frontLabels = new List<string>();
    }

    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }
        public bool Playing => state == State.Playing;
        public bool InBattle => state != State.Idle;
        public BattleTerrain Terrain { get; } = new BattleTerrain();
        /// <summary>Raised when the player leaves a finished battle; true if it was won.</summary>
        public event System.Action<bool> BattleEnded;

        enum State { Idle, Playing, Won, Lost }

        const int Cols = 7, Rows = 4;
        const float SlotSpacing = 1.8f;
        const float GridFrontZ = -0.4f;              // our unit grid sits between the sandbags and the city
        const float GuiRefHeight = 720f, TopBar = 44f, BottomBar = 76f;

        readonly List<Enemy> enemies = new List<Enemy>();
        readonly Stack<Enemy> enemyPool = new Stack<Enemy>();
        readonly List<Projectile> allProjectiles = new List<Projectile>();
        readonly Stack<Projectile> projectilePool = new Stack<Projectile>();

        Camera cam;
        Transform enemyRoot, unitRoot, projectileRoot;
        GameObject battleRoot;
        Transform terrainRoot;
        Transform[] slotMarkers;
        Transform city;
        int capitalSlot = -1;
        BattleSetup setup = new BattleSetup();
        Vector3[] slotPos;
        Unit[] slots;
        Transform selectionRing;
        GameObject[] frontWarnings;

        State state;
        int gold, wave, summonCount, spawnLeft, spawnIdCounter, capitalHp, selected = -1;
        float waveTimer, spawnTimer, messageTimer;
        string message = "";
        GUIStyle hudStyle, labelStyle, bigStyle, buttonStyle;

        void Awake()
        {
            I = this;
            SetupCamera();
            BuildBoard();
            state = State.Idle;
            battleRoot.SetActive(false);
        }

        public void StartBattle(BattleSetup s)
        {
            setup = s;
            if (setup.fronts.Count == 0) { setup.fronts.Add(0); setup.frontLabels.Add("적군"); }
            battleRoot.SetActive(true);
            SetBattleCamera();
            BuildTerrain();
            ResetGame();
        }

        void LeaveBattle()
        {
            bool won = state == State.Won;
            ClearBattle();
            state = State.Idle;
            battleRoot.SetActive(false);
            BattleEnded?.Invoke(won);
        }

        void SetupCamera()
        {
            cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            if (FindAnyObjectByType<Light>() == null)
            {
                var light = new GameObject("Sun").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                light.shadows = LightShadows.Soft;
            }
        }

        /// <summary>45-degree perspective view from behind our lines, looking out at the incoming armies.</summary>
        void SetBattleCamera()
        {
            cam.orthographic = false;
            cam.fieldOfView = 42f;
            var rot = Quaternion.Euler(45f, 0f, 0f);
            cam.transform.rotation = rot;
            cam.transform.position = new Vector3(0, 0, -0.5f) + rot * new Vector3(0, 0, -23f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 120f;
            var sky = new Color(0.62f, 0.7f, 0.78f);
            cam.backgroundColor = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sky;
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 55f;
        }

        Vector3 SlotWorld(int i) => slotPos[i] + Vector3.up * Terrain.Height(slotPos[i]);

        void BuildTerrain()
        {
            for (int i = terrainRoot.childCount - 1; i >= 0; i--) Destroy(terrainRoot.GetChild(i).gameObject);
            Terrain.Build(terrainRoot, setup.seed, setup.biome, setup.fronts, slotPos);
            for (int i = 0; i < slotMarkers.Length; i++)
                slotMarkers[i].position = SlotWorld(i) + Vector3.up * 0.03f;
            city.position = BattleTerrain.CityPos;
        }

        void BuildBoard()
        {
            battleRoot = new GameObject("Battle");
            enemyRoot = new GameObject("Enemies").transform;
            unitRoot = new GameObject("Units").transform;
            projectileRoot = new GameObject("Projectiles").transform;
            var board = new GameObject("Board").transform;
            foreach (var t in new[] { enemyRoot, unitRoot, projectileRoot, board }) t.SetParent(battleRoot.transform, false);

            terrainRoot = new GameObject("Terrain").transform;
            terrainRoot.SetParent(battleRoot.transform, false);

            // Our city at the near edge of the field
            city = new GameObject("City").transform;
            city.SetParent(board, false);
            var wall = new Color(0.3f, 0.32f, 0.38f);
            Shapes.Prim(PrimitiveType.Cube, "CityBase", city, wall, new Vector3(0, 0.15f, 0), new Vector3(3.2f, 0.3f, 1.8f));
            Shapes.Prim(PrimitiveType.Cube, "Tower1", city, new Color(0.55f, 0.58f, 0.65f), new Vector3(-0.9f, 0.9f, 0.2f), new Vector3(0.7f, 1.5f, 0.7f));
            Shapes.Prim(PrimitiveType.Cube, "Tower2", city, new Color(0.6f, 0.62f, 0.7f), new Vector3(0.9f, 0.7f, -0.1f), new Vector3(0.8f, 1.1f, 0.8f));
            Shapes.Prim(PrimitiveType.Cylinder, "Hq", city, new Color(0.95f, 0.8f, 0.3f), new Vector3(0, 1.1f, 0.3f), new Vector3(0.6f, 0.95f, 0.6f));
            Shapes.Prim(PrimitiveType.Cube, "Flag", city, new Color(0.2f, 0.4f, 0.9f), new Vector3(0.35f, 2.35f, 0.3f), new Vector3(0.6f, 0.35f, 0.04f));

            // Red beacons at the lane entrances show which fronts are attacking this wave
            var warn = new Color(0.9f, 0.1f, 0.08f);
            frontWarnings = new GameObject[4];
            for (int f = 0; f < 4; f++)
            {
                frontWarnings[f] = new GameObject($"Front{f}");
                frontWarnings[f].transform.SetParent(board, false);
                for (int m = 0; m < (f == 3 ? 2 : 1); m++)
                {
                    Vector3 entry = BattleTerrain.LanePath(f, m == 1)[0];
                    entry = Vector3.MoveTowards(entry, BattleTerrain.LanePath(f, m == 1)[1], 3f);
                    Shapes.Prim(PrimitiveType.Cylinder, "Beacon", frontWarnings[f].transform, warn, entry + Vector3.up * 1.5f, new Vector3(0.25f, 1.5f, 0.25f), false);
                    Shapes.Prim(PrimitiveType.Sphere, "Light", frontWarnings[f].transform, new Color(1f, 0.3f, 0.2f), entry + Vector3.up * 3.2f, Vector3.one * 0.6f, false);
                }
            }

            slotPos = new Vector3[Cols * Rows];
            slots = new Unit[slotPos.Length];
            slotMarkers = new Transform[slotPos.Length];
            for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
            {
                int i = r * Cols + c;
                slotPos[i] = new Vector3((c - (Cols - 1) / 2f) * SlotSpacing, 0, GridFrontZ - (Rows - 1 - r) * SlotSpacing);
                slotMarkers[i] = Shapes.Prim(PrimitiveType.Cube, "Slot", board, new Color(0.2f, 0.22f, 0.2f), slotPos[i] + Vector3.up * 0.03f,
                    new Vector3(1.45f, 0.02f, 1.45f), false).transform;
            }

            selectionRing = Shapes.Prim(PrimitiveType.Cube, "Selection", board, new Color(1f, 0.85f, 0.1f), Vector3.zero,
                new Vector3(1.6f, 0.03f, 1.6f), false).transform;
            selectionRing.gameObject.SetActive(false);
        }

        void ClearBattle()
        {
            for (int i = enemies.Count - 1; i >= 0; i--) ReleaseEnemy(enemies[i]);
            foreach (var p in allProjectiles) Release(p);
            for (int i = 0; i < slots.Length; i++) RemoveUnit(i);
            Select(-1);
        }

        void ResetGame()
        {
            ClearBattle();

            state = State.Playing;
            gold = GameConfig.StartGold + setup.bonusGold;
            wave = 0;
            summonCount = 0;
            spawnLeft = 0;
            capitalHp = GameConfig.CapitalMaxHp;
            SetFronts(0);
            waveTimer = GameConfig.FirstWaveDelay;
            ShowMessage($"{setup.title}: 고지는 사거리+30%, 숲과 강은 적을 늦추고, 도로는 적이 빨라요 (Space: 소환)");
        }

        // ---------------------------------------------------------------- loop

        void Update()
        {
            if (state != State.Playing) return;
            float dt = Time.deltaTime;
            messageTimer -= dt;

            if (wave < setup.finalWave)
            {
                waveTimer -= dt;
                if (waveTimer <= 0f) StartNextWave();
            }

            if (spawnLeft > 0)
            {
                spawnTimer -= dt;
                if (spawnTimer <= 0f)
                {
                    SpawnSquad();
                    spawnTimer = GameConfig.SpawnInterval;
                }
            }

            if (capitalHp <= 0) state = State.Lost;
            else if (wave >= setup.finalWave && spawnLeft == 0 && enemies.Count == 0) state = State.Won;
        }

        void StartNextWave()
        {
            wave++;
            waveTimer = GameConfig.WaveDuration;
            spawnLeft = IsBossWave(wave) ? 1 : GameConfig.EnemiesPerWave;
            spawnTimer = 0f;
            gold += GameConfig.WaveStartBonus;
            int fronts = ActiveFronts(wave);
            bool newFront = wave > 1 && fronts > ActiveFronts(wave - 1);
            SetFronts(fronts);
            string front = newFront
                ? $" / {setup.frontLabels[fronts - 1]}이(가) {GameConfig.FrontNames[setup.fronts[fronts - 1]]}에서 참전!"
                : "";
            ShowMessage((IsBossWave(wave) ? $"웨이브 {wave}: 보스 등장!"
                : GameConfig.IsArmoredWave(wave) ? $"웨이브 {wave}: 기갑 부대 (대전차병이 효과적)"
                : $"웨이브 {wave}") + front);
        }

        void SpawnSquad()
        {
            bool boss = IsBossWave(wave);
            bool armored = boss || GameConfig.IsArmoredWave(wave);
            int front = setup.fronts[Random.Range(0, ActiveFronts(wave))];
            Vector3[] lane = BattleTerrain.LanePath(front, Random.value < 0.5f);
            int size = boss ? 1 : Mathf.Min(spawnLeft, Random.Range(GameConfig.SquadMin, GameConfig.SquadMax + 1));
            float hp = GameConfig.EnemyHp(wave) * setup.hpMul * (boss ? 30f : armored ? 1.5f : 1f);
            float speed = boss ? 0.8f : armored ? 1.3f : 1.9f;
            for (int k = 0; k < size; k++)
            {
                var e = enemyPool.Count > 0 ? enemyPool.Pop() : Enemy.Create(enemyRoot);
                // Spread the squad across and along the road so it reads as a marching column.
                var spread = new Vector3(Random.Range(-1.1f, 1.1f), 0, Random.Range(-0.6f, 1.6f) + k * 0.5f);
                e.Init(lane, spread, hp, speed * Random.Range(0.92f, 1.08f), armored, boss, ++spawnIdCounter);
                enemies.Add(e);
            }
            spawnLeft -= size;
        }

        bool IsBossWave(int w) => GameConfig.IsBossWave(w) || w == setup.finalWave;

        int ActiveFronts(int w) => Mathf.Clamp(GameConfig.FrontsForWave(Mathf.Max(1, w)), 1, setup.fronts.Count);

        void SetFronts(int count)
        {
            foreach (var w in frontWarnings) w.SetActive(false);
            for (int i = 0; i < count; i++) frontWarnings[setup.fronts[i]].SetActive(true);
        }

        // ---------------------------------------------------------------- combat API

        public Enemy FindTarget(Vector3 from, float range)
        {
            Enemy best = null;
            float bestSq = range * range;
            for (int i = 0; i < enemies.Count; i++)
            {
                Vector3 v = enemies[i].transform.position - from;
                v.y = 0;
                float d = v.sqrMagnitude;
                if (d <= bestSq) { bestSq = d; best = enemies[i]; }
            }
            return best;
        }

        public void Fire(Unit u, Enemy target)
        {
            Projectile p;
            if (projectilePool.Count > 0) p = projectilePool.Pop();
            else { p = Projectile.Create(projectileRoot); allProjectiles.Add(p); }
            var def = GameConfig.Units[(int)u.Type];
            p.Init(u.Muzzle, target, GameConfig.Damage(u.Type, u.Tier), def.splash, def.antiArmor);
        }

        public void Splash(Vector3 center, float radius, float dmg, bool antiArmor)
        {
            float sq = radius * radius;
            // Backwards: a kill removes the current element only, which is safe here.
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                Vector3 v = enemies[i].transform.position - center;
                v.y = 0;
                if (v.sqrMagnitude <= sq)
                    enemies[i].TakeDamage(dmg, antiArmor);
            }
        }

        public void OnEnemyKilled(Enemy e)
        {
            gold += e.Boss ? GameConfig.BossReward : GameConfig.KillReward;
            ReleaseEnemy(e);
        }

        public void OnEnemyReachedCapital(Enemy e)
        {
            capitalHp = Mathf.Max(0, capitalHp - e.CapitalDamage);
            ReleaseEnemy(e);
        }

        void ReleaseEnemy(Enemy e)
        {
            if (!enemies.Remove(e)) return;
            e.gameObject.SetActive(false);
            enemyPool.Push(e);
        }

        public void Release(Projectile p)
        {
            if (!p.gameObject.activeSelf) return;
            p.gameObject.SetActive(false);
            projectilePool.Push(p);
        }

        // ---------------------------------------------------------------- units

        int SummonCost => GameConfig.SummonBaseCost + summonCount * GameConfig.SummonCostStep;

        void Summon()
        {
            if (state != State.Playing) return;
            int slot = FreeSlot();
            if (slot < 0) { ShowMessage("빈 자리가 없어요. 조합하거나 판매하세요."); return; }
            if (gold < SummonCost) { ShowMessage("골드가 부족해요."); return; }
            gold -= SummonCost;
            summonCount++;
            int tier = Random.value < GameConfig.SummonTier1Chance ? 1 : 0;
            PlaceUnit(slot, RandomType(), tier);
            if (tier > 0) ShowMessage("행운! 희귀 유닛이 소환됐어요.");
        }

        int FreeSlot()
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] == null && !IsCapitalSlot(i)) return i;
            return -1;
        }

        bool IsCapitalSlot(int i) => i == capitalSlot;

        static UnitType RandomType() => (UnitType)Random.Range(0, GameConfig.Units.Length);

        void PlaceUnit(int slot, UnitType type, int tier)
        {
            RemoveUnit(slot);
            slots[slot] = Unit.Create(unitRoot, type, tier, SlotWorld(slot), Terrain.HillSlots[slot]);
        }

        void RemoveUnit(int slot)
        {
            if (slots[slot] == null) return;
            Destroy(slots[slot].gameObject);
            slots[slot] = null;
        }

        List<int> MatchingSlots(int slot)
        {
            var result = new List<int>();
            var u = slots[slot];
            if (u == null) return result;
            result.Add(slot);
            for (int i = 0; i < slots.Length; i++)
                if (i != slot && slots[i] != null && slots[i].Type == u.Type && slots[i].Tier == u.Tier)
                    result.Add(i);
            return result;
        }

        bool CanMerge(int slot) =>
            slot >= 0 && slots[slot] != null && slots[slot].Tier < GameConfig.MaxTier
            && MatchingSlots(slot).Count >= GameConfig.MergeCount;

        void Merge()
        {
            if (!CanMerge(selected)) return;
            var match = MatchingSlots(selected);
            int newTier = slots[selected].Tier + 1;
            for (int i = 0; i < GameConfig.MergeCount; i++) RemoveUnit(match[i]);
            var type = RandomType();
            PlaceUnit(selected, type, newTier);
            ShowMessage($"조합 성공: {GameConfig.TierNames[newTier]} {GameConfig.Units[(int)type].name}");
            Select(CanMerge(selected) ? selected : -1);
        }

        void Sell()
        {
            if (selected < 0 || slots[selected] == null) return;
            gold += GameConfig.SellValue(slots[selected].Tier);
            RemoveUnit(selected);
            Select(-1);
        }

        void Select(int slot)
        {
            selected = slot;
            selectionRing.gameObject.SetActive(slot >= 0);
            if (slot >= 0) selectionRing.position = SlotWorld(slot) + Vector3.up * 0.04f;
        }

        void HandleBoardClick(Vector2 screenPos)
        {
            // Pick the slot whose centre is closest on screen (works on hills and in perspective).
            int hit = -1;
            float best = 45f * 45f * (Screen.height / GuiRefHeight) * (Screen.height / GuiRefHeight);
            for (int i = 0; i < slotPos.Length; i++)
            {
                Vector3 sp = cam.WorldToScreenPoint(SlotWorld(i));
                float d = ((Vector2)sp - screenPos).sqrMagnitude;
                if (sp.z > 0 && d < best) { best = d; hit = i; }
            }
            if (hit < 0 || hit == selected || IsCapitalSlot(hit)) { Select(-1); return; }
            if (slots[hit] != null) { Select(hit); return; }
            if (selected >= 0)
            {
                // Move the selected unit into the empty slot.
                slots[hit] = slots[selected];
                slots[selected] = null;
                slots[hit].Place(SlotWorld(hit), Terrain.HillSlots[hit]);
            }
            Select(-1);
        }

        void ShowMessage(string text)
        {
            message = text;
            messageTimer = 3f;
        }

        // ---------------------------------------------------------------- UI (IMGUI: no assets or packages needed)

        void OnGUI()
        {
            if (state == State.Idle) return;
            Event e = Event.current;
            Vector2 rawMouse = e.mousePosition; // read before scaling the GUI matrix
            float s = Screen.height / GuiRefHeight;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1));
            float w = Screen.width / s;
            EnsureStyles();

            // Unit labels
            for (int i = 0; i < slots.Length; i++)
            {
                var u = slots[i];
                if (u == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(u.transform.position + Vector3.up * 1.4f);
                var r = new Rect(sp.x / s - 40, (Screen.height - sp.y) / s - 18, 80, 36);
                GUI.Label(r, $"{GameConfig.Units[(int)u.Type].name}\n{GameConfig.TierNames[u.Tier]}", labelStyle);
            }

            // Top HUD
            GUI.Box(new Rect(0, 0, w, TopBar), GUIContent.none);
            string next = wave < setup.finalWave ? $"다음 웨이브 {Mathf.CeilToInt(waveTimer)}초" : "마지막 웨이브";
            GUI.Label(new Rect(16, 8, w - 32, 30),
                $"{setup.title}     웨이브 {wave}/{setup.finalWave}     {next}     골드 {gold}     도시 체력 {capitalHp}/{GameConfig.CapitalMaxHp}     전선 {ActiveFronts(wave)}",
                hudStyle);

            // Bottom buttons
            GUI.Box(new Rect(0, GuiRefHeight - BottomBar, w, BottomBar), GUIContent.none);
            float bx = w / 2 - 250, by = GuiRefHeight - BottomBar + 12;
            GUI.enabled = state == State.Playing;
            if (GUI.Button(new Rect(bx, by, 160, 52), $"소환 ({SummonCost}G)", buttonStyle)) Summon();
            GUI.enabled = state == State.Playing && CanMerge(selected);
            if (GUI.Button(new Rect(bx + 170, by, 160, 52), "조합 (3개)", buttonStyle)) Merge();
            bool hasSel = selected >= 0 && slots[selected] != null;
            GUI.enabled = state == State.Playing && hasSel;
            string sell = hasSel ? $"판매 (+{GameConfig.SellValue(slots[selected].Tier)}G)" : "판매";
            if (GUI.Button(new Rect(bx + 340, by, 160, 52), sell, buttonStyle)) Sell();
            GUI.enabled = true;

            if (messageTimer > 0f)
                GUI.Label(new Rect(0, TopBar + 10, w, 30), message, bigStyle);

            if (state != State.Playing)
            {
                var box = new Rect(w / 2 - 200, GuiRefHeight / 2 - 90, 400, 180);
                GUI.Box(box, GUIContent.none);
                GUI.Label(new Rect(box.x, box.y + 25, box.width, 40),
                    state == State.Won ? $"{setup.title} 승리! 영토를 확보했어요" : $"패배: 웨이브 {wave}에서 도시 함락", bigStyle);
                if (GUI.Button(new Rect(box.x + 100, box.y + 100, 200, 52), "세계 지도로", buttonStyle)) LeaveBattle();
            }

            // Board clicks and shortcuts (anything the buttons above did not consume)
            if (e.type == EventType.MouseDown && e.button == 0 && state == State.Playing)
            {
                float gy = rawMouse.y / s;
                if (gy > TopBar && gy < GuiRefHeight - BottomBar)
                {
                    HandleBoardClick(new Vector2(rawMouse.x, Screen.height - rawMouse.y));
                    e.Use();
                }
            }
            else if (e.type == EventType.KeyDown && state == State.Playing)
            {
                if (e.keyCode == KeyCode.Space) { Summon(); e.Use(); }
                else if (e.keyCode == KeyCode.M) { Merge(); e.Use(); }
                else if (e.keyCode == KeyCode.S) { Sell(); e.Use(); }
            }
        }

        void EnsureStyles()
        {
            if (hudStyle != null) return;
            hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            hudStyle.normal.textColor = Color.white;
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            labelStyle.normal.textColor = Color.white;
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            bigStyle.normal.textColor = new Color(1f, 0.95f, 0.6f);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold };
        }
    }
}
