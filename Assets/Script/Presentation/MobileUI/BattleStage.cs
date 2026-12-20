using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteSupplyDungeon.Presentation.MobileUI
{
    /// <summary>
    /// 밤 전투 무대의 움직이는 층. 점프는 없다. 전투 중에는 왼쪽 진형(모험가)과 오른쪽 진형(몬스터)이 제자리에서 천천히 흔들리고,
    /// 구름은 화면 밖에서 생겨 각자 바라보는 방향(L은 왼쪽, R은 오른쪽)으로 흘러 반대편 밖으로 나간다.
    /// 결과가 나오면 이긴 쪽에서 구름이 한꺼번에 쏟아져 들어오고, 승자는 그 구름과 함께 돌진해 화면 밖으로 나가며
    /// 패자는 뒤돌아서 그보다 앞서 화면 밖으로 도망간다.
    /// 땅 구름은 캐릭터와 깊이순으로 섞여 그려져, 구름 뒤에 선 캐릭터는 가리고 앞에 선 캐릭터는 가리지 않는다. 하늘 구름은 항상 맨 뒤.
    /// 연출 전용이며 게임 상태는 건드리지 않는다. NightScreen이 런타임에 만든다.
    /// </summary>
    public sealed class BattleStage : MonoBehaviour
    {
        public enum Side { Ally, Monster }

        // 기준 이미지(1300x1953) 좌표. y는 위에서부터. 배치를 손볼 땐 이 표만 고친다.
        const float RefW = 1300f;
        const float RefH = 1953f;

        struct ActorDef
        {
            public string key; public Side side; public float x, feetY, height; public bool floats;
            public ActorDef(string key, Side side, float x, float feetY, float height, bool floats = false)
            { this.key = key; this.side = side; this.x = x; this.feetY = feetY; this.height = height; this.floats = floats; }
        }

        static readonly ActorDef[] Actors =
        {
            new ActorDef(SkinKeys.BattleAllyBow, Side.Ally, 237, 1375, 215),
            new ActorDef(SkinKeys.BattleAllyCrossbowman, Side.Ally, 110, 1560, 235),
            new ActorDef(SkinKeys.BattleAllyElfMage, Side.Ally, 375, 1570, 230),
            new ActorDef(SkinKeys.BattleAllyGreatsword, Side.Ally, 590, 1490, 270),
            new ActorDef(SkinKeys.BattleAllyMage, Side.Ally, 183, 1795, 245),
            new ActorDef(SkinKeys.BattleAllyWarrior, Side.Ally, 560, 1710, 320),
            new ActorDef(SkinKeys.BattleMonsterDragon, Side.Monster, 890, 1365, 315),
            new ActorDef(SkinKeys.BattleMonsterGhost, Side.Monster, 1145, 1030, 220, true),
            new ActorDef(SkinKeys.BattleMonsterOrc, Side.Monster, 832, 1665, 285),
            new ActorDef(SkinKeys.BattleMonsterPig, Side.Monster, 945, 1890, 255),
            new ActorDef(SkinKeys.BattleMonsterSkeleton, Side.Monster, 1182, 1770, 215),
            new ActorDef(SkinKeys.BattleMonsterWalkingMushroom, Side.Monster, 1205, 1420, 185),
        };

        // 구름 스프라이트: 방향별 두 장(L은 왼쪽, R은 오른쪽으로 간다)
        static readonly string[] CloudsLeft = { SkinKeys.BattleCloudL01, SkinKeys.BattleCloudL02 };
        static readonly string[] CloudsRight = { SkinKeys.BattleCloudR01, SkinKeys.BattleCloudR02 };

        // 연출 수치(전부 프레임 너비/높이 비율 기준 — 화면 크기가 바뀌어도 같게 보이도록)
        const float OutcomeMaxSeconds = 1.8f;   // 이 시간이 넘으면 대기를 끝낸다
        const float WinnerDelay = 0.1f, WinnerRamp = 0.25f, WinnerSpeed = 1.4f;
        const float LoserDelay = 0.1f, LoserRamp = 0.2f, LoserSpeed = 1.6f; // 패자가 승자보다 앞서도록 약간 더 빠르다
        const float ActorKillMin = -0.35f, ActorKillMax = 1.35f;
        const int WaveGround = 10, WaveSky = 4;
        const float WaveSpeed = 1.4f;

        enum Mode { Idle, Outcome, Final }

        sealed class Actor
        {
            public RectTransform rt;
            public Image image;
            public Side side;
            public bool floats;
            public float u;            // 기준 위치(프레임 너비 단위)
            public float refSize;      // 높이
            public float aspect = 1f;
            public float phase, swayPeriod, phase2;
            public float depth;        // 발 y(기준 px, 위에서부터). 클수록 앞
        }

        sealed class Cloud
        {
            public RectTransform rt;
            public Image image;
            public float u, v, widthFrac, speedFrac, dir, aspect = 1f;
            public bool sky;     // 하늘 구름: 항상 캐릭터 뒤
            public float depth;  // 땅 구름 깊이(기준 px). 배우 depth와 같은 기준
        }

        RectTransform frame;
        RectTransform cloudRoot;      // 하늘 구름 층(항상 맨 뒤)
        Image artFront;
        readonly List<Actor> actors = new List<Actor>();
        readonly List<Cloud> clouds = new List<Cloud>();
        Mode mode = Mode.Idle;
        bool alliesWon;
        float idleStart, outcomeStart, nextSpawn;
        System.Random rng = new System.Random(1);

        public bool HasOutcome => mode != Mode.Idle;
        public bool AlliesWon => alliesWon;
        public int VisibleAllyCount => CountVisible(Side.Ally);
        public int VisibleMonsterCount => CountVisible(Side.Monster);
        public int ActiveCloudCount => clouds.Count;

        int CountVisible(Side side)
        {
            int n = 0;
            foreach (var e in actors)
                if (e.side == side && e.rt != null && e.rt.gameObject.activeSelf) n++;
            return n;
        }

        /// <summary>shaker 아래 siblingIndex 자리에 무대를 만든다(그림 위·드롭 아래).</summary>
        public static BattleStage Create(RectTransform shaker, Image artFront, int siblingIndex)
        {
            var go = new GameObject("BattleStage", typeof(RectTransform));
            go.layer = shaker.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(shaker, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetSiblingIndex(siblingIndex);

            var stage = go.AddComponent<BattleStage>();
            stage.artFront = artFront;
            stage.Build(rt);
            return stage;
        }

        void Build(RectTransform root)
        {
            var fgo = new GameObject("Frame", typeof(RectTransform));
            fgo.layer = root.gameObject.layer;
            frame = (RectTransform)fgo.transform;
            frame.SetParent(root, false);

            // 하늘 구름 층이 맨 뒤. 배우와 땅 구름의 순서는 SortDepth가 깊이로 정한다.
            var cgo = new GameObject("Clouds", typeof(RectTransform));
            cgo.layer = root.gameObject.layer;
            cloudRoot = (RectTransform)cgo.transform;
            cloudRoot.SetParent(frame, false);
            cloudRoot.anchorMin = Vector2.zero;
            cloudRoot.anchorMax = Vector2.one;
            cloudRoot.offsetMin = cloudRoot.offsetMax = Vector2.zero;

            var sorted = new List<ActorDef>(Actors);
            sorted.Sort((a, b) => a.feetY.CompareTo(b.feetY));
            foreach (var a in sorted) AddActor(a);

            ResetStage(1);
        }

        void AddActor(ActorDef def)
        {
            var go = new GameObject(def.key, typeof(RectTransform));
            go.layer = frame.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(frame, false);
            float u = def.x / RefW, v = 1f - def.feetY / RefH;
            rt.anchorMin = rt.anchorMax = new Vector2(u, v);
            rt.pivot = new Vector2(0.5f, 0f);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = false;

            var e = new Actor { rt = rt, image = img, side = def.side, floats = def.floats, u = u, refSize = def.height, depth = def.feetY };
            var sprite = SkinProvider.Current != null ? SkinProvider.Current.Get(def.key) : null;
            if (sprite != null)
            {
                img.sprite = sprite;
                e.aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
            }
            else go.SetActive(false); // 그림이 없으면 그 요소만 끈다
            actors.Add(e);
        }

        void DestroyAllClouds()
        {
            foreach (var c in clouds)
                if (c.rt != null) Destroy(c.rt.gameObject);
            clouds.Clear();
        }

        /// <summary>대기 상태로 되돌린다: 구름 제거, 배우 모두 보이고 정면, 오프셋 없음, 난수·시계·구름 생성 재시작.</summary>
        public void ResetStage(int seed)
        {
            rng = new System.Random(seed);
            mode = Mode.Idle;
            alliesWon = false;
            idleStart = Time.unscaledTime;
            DestroyAllClouds();
            foreach (var e in actors)
            {
                e.phase = Rand();
                e.phase2 = Rand();
                e.swayPeriod = Lerp(1.6f, 2.2f, Rand());
                e.rt.localScale = Vector3.one;
                e.rt.anchoredPosition = Vector2.zero;
                e.rt.gameObject.SetActive(e.image.sprite != null);
            }
            SpawnAmbient();
            nextSpawn = Time.unscaledTime + Lerp(0.5f, 1.0f, Rand());
        }

        /// <summary>결과 연출을 재생하고 끝날 때까지 기다린다. 움직임은 LateUpdate가 하므로 호출한 코루틴이 멈춰도 무대는 끝까지 간다.</summary>
        public IEnumerator PlayOutcome(bool alliesWin)
        {
            alliesWon = alliesWin;
            mode = Mode.Outcome; // Idle이 아니므로 평시 구름 생성은 여기서 멈춘다
            outcomeStart = Time.unscaledTime;
            SpawnWave(alliesWin ? 1f : -1f);
            while (Time.unscaledTime - outcomeStart < OutcomeMaxSeconds && AnyActorActive()) yield return null;
        }

        /// <summary>건너뛰기용: 결과의 마지막 모습으로 바로 간다(배우 전원 퇴장, 구름 없음, 생성 없음).</summary>
        public void ShowOutcomeFinal(bool alliesWin)
        {
            alliesWon = alliesWin;
            mode = Mode.Final;
            outcomeStart = Time.unscaledTime - 100f;
            DestroyAllClouds();
            foreach (var e in actors) e.rt.gameObject.SetActive(false);
        }

        bool AnyActorActive()
        {
            foreach (var e in actors)
                if (e.rt != null && e.rt.gameObject.activeSelf) return true;
            return false;
        }

        // ---------- 구름 생성 ----------

        Cloud NewCloud(float dir, float y, float widthFrac, float speedFrac, bool sky)
        {
            var keys = dir > 0f ? CloudsRight : CloudsLeft;
            string key = keys[rng.Next(keys.Length)];
            var sprite = SkinProvider.Current != null ? SkinProvider.Current.Get(key) : null;
            if (sprite == null) return null;

            var go = new GameObject(key, typeof(RectTransform));
            go.layer = frame.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(sky ? cloudRoot : frame, false); // 땅 구름은 배우와 형제여야 깊이로 섞인다
            float v = 1f - y / RefH;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, v);
            rt.pivot = new Vector2(0.5f, 0.5f);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = false;
            img.sprite = sprite;

            var c = new Cloud
            {
                rt = rt, image = img, sky = sky, v = v, dir = dir, widthFrac = widthFrac, speedFrac = speedFrac,
                aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height),
            };
            // 프레임은 그림 비율이라 너비/aspect가 기준 px 높이. 아래 가장자리는 투명하게 번져 0.5 대신 0.4
            c.depth = y + 0.4f * (widthFrac * RefW / c.aspect);
            // 처음엔 자기가 온 쪽 화면 밖에서 시작한다(아래 위치 보정은 호출부에서 offset을 더한다)
            c.u = dir > 0f ? -widthFrac / 2f - 0.02f : 1f + widthFrac / 2f + 0.02f;
            clouds.Add(c);
            return c;
        }

        // 깊이 정렬: 하늘 구름은 cloudRoot 안에서 아래쪽이 앞, Frame 안에서는 배우·땅 구름을 depth 오름차순(같으면 배우가 뒤)으로.
        // 배우 depth는 고정이라 생성 때만 부르면 된다.
        void SortDepth()
        {
            var sky = clouds.FindAll(c => c.sky);
            sky.Sort((a, b) => b.v.CompareTo(a.v));
            for (int i = 0; i < sky.Count; i++) sky[i].rt.SetSiblingIndex(i);

            var items = new List<KeyValuePair<float, KeyValuePair<int, RectTransform>>>(); // (depth, (배우 1 / 구름 0, rt))
            foreach (var a in actors)
                if (a.rt != null) items.Add(new KeyValuePair<float, KeyValuePair<int, RectTransform>>(a.depth, new KeyValuePair<int, RectTransform>(1, a.rt)));
            foreach (var c in clouds)
                if (!c.sky) items.Add(new KeyValuePair<float, KeyValuePair<int, RectTransform>>(c.depth, new KeyValuePair<int, RectTransform>(0, c.rt)));
            items.Sort((x, y) => { int d = x.Key.CompareTo(y.Key); return d != 0 ? d : x.Value.Key.CompareTo(y.Value.Key); });
            cloudRoot.SetSiblingIndex(0);
            for (int i = 0; i < items.Count; i++) items[i].Value.Value.SetSiblingIndex(i + 1);
        }

        void SpawnAmbient()
        {
            float dir = rng.NextDouble() < 0.5 ? 1f : -1f;
            bool sky = Rand() < 0.3f;
            float y = sky ? Lerp(250f, 600f, Rand()) : Lerp(1050f, 1900f, Rand());
            float width = Lerp(380f, 560f, Rand()) / RefW;
            float speed = Lerp(0.15f, 0.25f, Rand());
            if (NewCloud(dir, y, width, speed, sky) != null) SortDepth();
        }

        // 이긴 쪽에서 구름 14장이 한꺼번에 들어온다. 시작 위치를 엇갈리게 해 한 덩어리로 밀려오게 한다.
        void SpawnWave(float charge)
        {
            var ys = new List<float>();
            var ground = new List<bool>(); // 땅 구름 여부(섞을 때 같이 움직인다)
            for (int i = 0; i < WaveGround; i++)
                { ys.Add(Lerp(1050f, 1900f, i / (float)(WaveGround - 1)) + (Rand() * 2f - 1f) * 40f); ground.Add(true); }
            for (int i = 0; i < WaveSky; i++)
                { ys.Add(Lerp(250f, 650f, i / (float)(WaveSky - 1)) + (Rand() * 2f - 1f) * 40f); ground.Add(false); }
            for (int i = ys.Count - 1; i > 0; i--) // 섞어서 k번째가 어느 높이든 되게
            {
                int j = rng.Next(i + 1);
                float t = ys[i]; ys[i] = ys[j]; ys[j] = t;
                bool g = ground[i]; ground[i] = ground[j]; ground[j] = g;
            }
            for (int k = 0; k < ys.Count; k++)
            {
                float width = Lerp(450f, 650f, Rand()) / RefW;
                var c = NewCloud(charge, ys[k], width, WaveSpeed, !ground[k]); // 땅 구름은 배우와 깊이 정렬, 하늘 구름은 맨 뒤
                if (c == null) continue;
                float offset = k * 0.06f + Lerp(0f, 0.08f, Rand());
                c.u += -charge * offset; // 출발 쪽 바깥으로 더 밀어낸다
            }
            SortDepth();
        }

        // ---------- 매 프레임 ----------

        void LateUpdate()
        {
            if (frame == null || artFront == null) return;
            var src = artFront.rectTransform;
            frame.anchorMin = src.anchorMin;
            frame.anchorMax = src.anchorMax;
            frame.pivot = src.pivot;
            frame.anchoredPosition = src.anchoredPosition;
            frame.sizeDelta = src.sizeDelta;

            float w = frame.rect.width, h = frame.rect.height;
            if (w <= 0f || h <= 0f) return;

            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            float t = now - idleStart;
            float o = mode == Mode.Idle ? 0f : now - outcomeStart;
            float charge = alliesWon ? 1f : -1f; // 이긴 쪽이 향하는 방향(+가 오른쪽)
            var c0 = artFront.color;
            var tint = new Color(c0.r, c0.g, c0.b, 1f);

            if (mode == Mode.Idle && now >= nextSpawn)
            {
                SpawnAmbient();
                nextSpawn = now + Lerp(0.5f, 1.0f, Rand());
            }

            UpdateClouds(w, dt, tint);
            UpdateActors(w, h, t, o, charge, tint);
        }

        void UpdateClouds(float w, float dt, Color tint)
        {
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                var c = clouds[i];
                c.u += c.dir * c.speedFrac * dt;
                bool gone = (c.dir > 0f && c.u - c.widthFrac / 2f > 1.02f) || (c.dir < 0f && c.u + c.widthFrac / 2f < -0.02f);
                if (gone)
                {
                    Destroy(c.rt.gameObject);
                    clouds.RemoveAt(i);
                    continue;
                }
                float cw = c.widthFrac * w;
                c.rt.sizeDelta = new Vector2(cw, cw / c.aspect);
                c.rt.anchoredPosition = new Vector2(c.u * w, 0f);
                c.image.color = tint;
            }
        }

        // 속도가 delay 뒤 0에서 maxSpeed까지 선형으로 오르는 이동 거리(프레임 너비 단위): 속도의 적분
        static float Distance(float o, float delay, float ramp, float maxSpeed)
        {
            float s = o - delay;
            if (s <= 0f) return 0f;
            if (s < ramp) return maxSpeed * s * s / (2f * ramp);
            return maxSpeed * ramp * 0.5f + maxSpeed * (s - ramp);
        }

        void UpdateActors(float w, float h, float t, float o, float charge, Color tint)
        {
            foreach (var e in actors)
            {
                if (e.rt == null || !e.rt.gameObject.activeSelf) continue;
                e.image.color = tint;

                float ah = e.refSize / RefH * h;
                e.rt.sizeDelta = new Vector2(ah * e.aspect, ah);

                bool outcome = mode != Mode.Idle;
                bool loser = outcome && !IsWinner(e.side);
                float px = 0f;
                if (outcome)
                {
                    px = loser
                        ? charge * w * Distance(o, LoserDelay, LoserRamp, LoserSpeed)
                        : charge * w * Distance(o, WinnerDelay, WinnerRamp, WinnerSpeed);
                    if (e.u + px / w < ActorKillMin || e.u + px / w > ActorKillMax)
                    {
                        e.rt.gameObject.SetActive(false);
                        continue;
                    }
                }
                e.rt.localScale = new Vector3(loser ? -1f : 1f, 1f, 1f);

                // 유령만 둥실 떠 있는다(점프 아님). 패자는 도망 중이라 제외.
                float y = 0f;
                if (e.floats && !loser)
                    y = 0.012f * h * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (t / 1.6f + e.phase)));

                // 적 쪽으로 다가갔다 물러나는 느린 흔들림: 대기 중에만(돌진·도주와 섞이면 어색하다)
                float sway = 0f;
                if (!outcome)
                {
                    float toward = e.side == Side.Ally ? 1f : -1f;
                    sway = toward * 0.012f * w * Mathf.Sin(2f * Mathf.PI * (t / e.swayPeriod + e.phase2));
                }
                e.rt.anchoredPosition = new Vector2(px + sway, y);
            }
        }

        bool IsWinner(Side side) => (side == Side.Ally) == alliesWon;

        float Rand() => (float)rng.NextDouble();

        static float Lerp(float a, float b, float k) => a + (b - a) * k;
    }
}
