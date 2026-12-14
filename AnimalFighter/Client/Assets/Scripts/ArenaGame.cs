using System;
using System.Collections.Generic;
using UnityEngine;
using static AnimalFighter.Client.ArenaArt;

namespace AnimalFighter.Client
{
    public class ArenaGame : MonoBehaviour
    {
        enum Page
        {
            Connect,
            Lobby,
            Play,
            Result
        }

        Page page;
        ArenaConnection net;
        string nickname, host, note = "", token, matchId, outcome;
        int me, required = 2, capacity = 4, lastTick = -1, sequence, remaining = 120, tcpPort, udpPort;
        bool connecting, sudden, readyPending;
        float nextInput, safeRadius = -1;
        float resultAt = -1, lastKnockout = -1;
        int lastHitTick = -1, lastPickupTick = -1;
        readonly CombatFeedback feedback = new CombatFeedback();
        static readonly Color Ember = new Color32(255, 112, 68, 255);
        static readonly Color Signal = new Color32(119, 43, 34, 255);
        Player[] room = Array.Empty<Player>(), players = Array.Empty<Player>();
        Obstacle[] obstacles = Array.Empty<Obstacle>();
        Pickup[] items = Array.Empty<Pickup>();
        readonly Dictionary<string, Texture2D> itemIcons = new Dictionary<string, Texture2D>();
        readonly List<(PickupEvent Item, float Started)> collected = new List<(PickupEvent, float)>();
        Bullet[] bullets = Array.Empty<Bullet>();
        Score[] scores = Array.Empty<Score>();
        readonly Dictionary<int, Vector2> positions = new Dictionary<int, Vector2>();
        readonly Rect field = new Rect(64, 86, 832, 499);
        Texture2D grass, hitFox, crate;
        AudioSource hitAudio;
        readonly Texture2D[] foxes = new Texture2D[4];
        GUIStyle label, edit;
        Font font;
        static string Arg(string key, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            new GameObject("Arena").AddComponent<ArenaGame>();
        }

        void Awake()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            var camera = gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Night;
            camera.cullingMask = 0;
            if (FindAnyObjectByType<AudioListener>() == null)
                gameObject.AddComponent<AudioListener>();
            hitAudio = gameObject.AddComponent<AudioSource>();
            hitAudio.playOnAwake = false;
            hitAudio.volume = .65f;
            hitAudio.clip = Resources.Load<AudioClip>("Hit");
            nickname = Arg("-nick", "여우" + Guid.NewGuid().ToString("N").Substring(0, 4));
            host = Arg("-host", "127.0.0.1");
            if (!int.TryParse(Arg("-tcp", "7777"), out tcpPort))
                tcpPort = 7777;
            if (!int.TryParse(Arg("-udp", "7778"), out udpPort))
                udpPort = 7778;
            grass = Meadow();
            crate = Tile(ArenaTiles.Crate);
            foreach (string kind in new[] { "heal", "speed", "rapid", "large" })
                itemIcons.Add(kind, Tile(ArenaTiles.Icon(kind)));
            hitFox = Fox(Cream);
            for (int i = 0; i < foxes.Length; i++)
                foxes[i] = Fox(Coats[i]);
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Segoe UI", "Arial" }, 24);
        }

        void Join()
        {
            if (string.IsNullOrWhiteSpace(nickname) || string.IsNullOrWhiteSpace(host))
                return;
            net?.Dispose();
            net = new ArenaConnection();
            note = "서버에 연결 중…";
            connecting = true;
            _ = net.Join(host.Trim(), tcpPort, udpPort, nickname.Trim());
        }

        void Leave(string reason)
        {
            net?.Dispose();
            net = null;
            me = 0;
            connecting = false;
            readyPending = false;
            feedback.Reset();
            collected.Clear();
            resultAt = lastKnockout = -1;
            page = Page.Connect;
            note = reason;
        }

        void Update()
        {
            if (net == null)
                return;
            while (net != null && net.TryRead(out var json))
                Handle(Packet.Read(json));
            if (net == null)
                return;
            string failure = net.TakeFailure();
            if (failure != null)
            {
                Leave(failure);
                return;
            }

            string snapshot = net.TakeSnapshot();
            float now = Time.unscaledTime;
            feedback.Prune(now);
            for (int i = collected.Count - 1; i >= 0; i--)
                if (now - collected[i].Started >= .75f)
                    collected.RemoveAt(i);
            if (resultAt >= 0)
            {
                if (now >= resultAt)
                {
                    page = Page.Result;
                    resultAt = -1;
                }
                return;
            }
            if (snapshot != null && page == Page.Play)
            {
                var state = Packet.Read(snapshot);
                if (state.Type == "state" && state.MatchId == matchId && state.Tick > lastTick)
                {
                    lastTick = state.Tick;
                    players = state.Players ?? Array.Empty<Player>();
                    bullets = state.Bullets ?? Array.Empty<Bullet>();
                    items = state.Items ?? Array.Empty<Pickup>();
                    remaining = state.Remaining;
                    sudden = state.Sudden;
                    feedback.SetSudden(sudden, now);
                    safeRadius = state.SafeRadius;
                }
            }

            if (page != Page.Play)
                return;
            foreach (var p in players)
            {
                Vector2 target = new Vector2(p.X, p.Y);
                positions[p.Id] = positions.TryGetValue(p.Id, out var old) ? Vector2.Lerp(old, target, 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime)) : target;
            }

            if (Time.unscaledTime < nextInput)
                return;
            nextInput = Time.unscaledTime + 1f / 30f;
            int dx = 0, dy = 0;
            bool fire = false;
            if (Application.isFocused)
            {
                dx = (Key(KeyCode.D, KeyCode.RightArrow) ? 1 : 0) - (Key(KeyCode.A, KeyCode.LeftArrow) ? 1 : 0);
                dy = (Key(KeyCode.W, KeyCode.UpArrow) ? 1 : 0) - (Key(KeyCode.S, KeyCode.DownArrow) ? 1 : 0);
                fire = Input.GetKey(KeyCode.Space);
            }

            net.SendInput(new Packet { Type = "input", Id = me, Token = token, MatchId = matchId, Seq = ++sequence, Dx = dx, Dy = dy, Fire = fire });
        }

        static bool Key(KeyCode a, KeyCode b) => Input.GetKey(a) || Input.GetKey(b);
        void Handle(Packet packet)
        {
            switch (packet.Type)
            {
                case "welcome":
                    me = packet.Id;
                    token = packet.Token;
                    page = Page.Lobby;
                    connecting = false;
                    note = "";
                    break;
                case "room":
                    room = packet.Players ?? Array.Empty<Player>();
                    required = packet.Required;
                    capacity = Mathf.Max(required, packet.Capacity);
                    readyPending = false;
                    break;
                case "start":
                    matchId = packet.MatchId;
                    obstacles = packet.Obstacles ?? Array.Empty<Obstacle>();
                    items = packet.Items ?? Array.Empty<Pickup>();
                    collected.Clear();
                    lastPickupTick = -1;
                    players = packet.Players ?? Array.Empty<Player>();
                    page = Page.Play;
                    remaining = 120;
                    lastTick = -1;
                    sequence = 0;
                    nextInput = 0;
                    safeRadius = -1;
                    sudden = false;
                    feedback.Reset();
                    resultAt = lastKnockout = -1;
                    lastHitTick = -1;
                    bullets = Array.Empty<Bullet>();
                    positions.Clear();
                    break;
                case "pickup":
                    if (packet.MatchId != matchId || page != Page.Play || resultAt >= 0 ||
                        packet.Tick <= lastPickupTick || packet.Pickups == null)
                        return;
                    lastPickupTick = packet.Tick;
                    foreach (var pickup in packet.Pickups)
                        collected.Add((pickup, Time.unscaledTime));
                    break;
                case "hit":
                    if (packet.MatchId != matchId || page != Page.Play || resultAt >= 0 ||
                        packet.Tick <= lastHitTick || packet.Hits == null || packet.Hits.Length == 0)
                        return;
                    lastHitTick = packet.Tick;
                    if (Application.isFocused && hitAudio.clip != null)
                        hitAudio.Play();
                    foreach (var hit in packet.Hits)
                    {
                        feedback.Hit(hit, Time.unscaledTime);
                        if (hit.Knockout)
                            lastKnockout = Time.unscaledTime;
                    }
                    break;
                case "end":
                    if (packet.MatchId != matchId || page != Page.Play)
                        return;
                    scores = packet.Results ?? Array.Empty<Score>();
                    outcome = packet.Outcome;
                    if (lastKnockout >= 0 && Time.unscaledTime < lastKnockout + .30f)
                    {
                        foreach (var score in scores)
                        {
                            var player = Array.Find(players, p => p.Id == score.Id);
                            if (player == null) continue;
                            player.Hp = score.Hp;
                            player.Alive = score.Hp > 0 && !score.Left;
                        }
                        resultAt = lastKnockout + .30f;
                    }
                    else
                        page = Page.Result;
                    break;
                case "error":
                    if (me == 0)
                        Leave(packet.Message);
                    else
                    {
                        readyPending = false;
                        note = packet.Message;
                    }

                    break;
            }
        }

        void OnDestroy()
        {
            net?.Dispose();
            Destroy(crate);
            foreach (var icon in itemIcons.Values)
                Destroy(icon);
        }

        void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label)
                {
                    font = font,
                    richText = false,
                    clipping = TextClipping.Clip
                };
                label.padding = new RectOffset();
                edit = new GUIStyle(GUI.skin.textField)
                {
                    font = font,
                    fontSize = 20,
                    alignment = TextAnchor.MiddleLeft
                };
                edit.padding = new RectOffset(12, 12, 2, 2);
            }

            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 640f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960 * scale) / 2, (Screen.height - 640 * scale) / 2), Quaternion.identity, new Vector3(scale, scale, 1));
            Box(new Rect(0, 0, 960, 640), Night);
            if (page == Page.Play)
                DrawMatch();
            else if (page == Page.Connect)
                DrawConnect();
            else if (page == Page.Lobby)
                DrawLobby();
            else
                DrawResult();
            GUI.matrix = previous;
        }

        void Text(Rect r, string value, int size, Color color, bool bold = false, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = color;
            label.alignment = anchor;
            GUI.Label(r, value, label);
        }

        bool Button(Rect r, string caption, bool enabled = true)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Box(r, enabled ? (hover ? Cream : Honey) : Moss);
            Text(r, caption, 21, Ink, true, TextAnchor.MiddleCenter);
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void Title(string sub)
        {
            Text(new Rect(50, 24, 700, 55), "ANIMAL FIGHTER", 42, Cream, true);
            Text(new Rect(53, 78, 640, 31), sub, 19, Fog);
        }

        void DrawConnect()
        {
            Title("애니멀 파이터   /   온라인 배틀로얄");
            Rect poster = new Rect(50, 140, 410, 392);
            GUI.DrawTexture(poster, grass, ScaleMode.ScaleAndCrop);
            Box(new Rect(90, 448, 330, 3), Cream);
            GUI.DrawTexture(new Rect(137, 225, 232, 218), foxes[0], ScaleMode.ScaleToFit);
            Text(new Rect(76, 462, 356, 48), "마지막까지 살아남으세요", 23, Cream, true, TextAnchor.MiddleCenter);
            Text(new Rect(502, 143, 400, 53), "대기실 입장", 35, Cream, true);
            Text(new Rect(504, 213, 340, 25), "닉네임", 16, Fog);
            nickname = GUI.TextField(new Rect(501, 246, 398, 48), nickname, 16, edit);
            Text(new Rect(504, 312, 340, 25), "서버 주소", 16, Fog);
            host = GUI.TextField(new Rect(501, 345, 398, 48), host, 128, edit);
            if (Button(new Rect(501, 428, 398, 58), connecting ? "연결 중…" : "입장하기", !connecting && nickname.Trim().Length > 0 && host.Trim().Length > 0))
                Join();
            Text(new Rect(501, 495, 401, 68), note, 15, Honey);
            Controls();
        }

        void Controls() => Text(new Rect(52, 590, 854, 43), "WASD / 방향키    이동·조준         SPACE    기본 공격", 16, Fog);
        void DrawLobby()
        {
            Title($"대기실   /   {room.Length}명 입장 · 정원 {capacity}명");
            Text(new Rect(55, 118, 840, 52), $"{required}명 이상 입장하고 모두 준비하면 시작합니다.", 24, Cream);
            bool mineReady = false;
            for (int i = 0; i < capacity; i++)
            {
                float y = 183 + i * 69;
                Rect row = new Rect(55, y, 850, 58);
                Box(row, Pine);
                if (i >= room.Length)
                {
                    Text(new Rect(80, y, 620, 58), "입장 대기", 18, Fog);
                    continue;
                }

                var p = room[i];
                GUI.DrawTexture(new Rect(75, y + 6, 48, 44), foxes[ColorIndex(p.Id)], ScaleMode.ScaleToFit);
                Text(new Rect(145, y, 480, 58), p.Name + (p.Id == me ? "  (나)" : ""), 21, Cream, true);
                Text(new Rect(646, y, 238, 58), p.Ready ? "준비 완료" : "준비 중", 19, p.Ready ? Leaf : Fog, false, TextAnchor.MiddleRight);
                if (p.Id == me)
                    mineReady = p.Ready;
            }

            if (Button(new Rect(552, 498, 354, 57), mineReady ? "준비 취소" : "준비하기", !readyPending))
            {
                readyPending = true;
                _ = net.Send(new Packet { Type = "ready", Ready = !mineReady });
            }

            if (Button(new Rect(55, 498, 145, 57), "나가기"))
                Leave("");
            Text(new Rect(221, 495, 320, 62), note, 15, Honey);
            Controls();
        }

        static int ColorIndex(int id) => Mathf.Abs(id - 1) % 4;
        Vector2 Point(float x, float y) => new Vector2(field.center.x + x * field.width / 20f, field.center.y - y * field.height / 12f);
        void DrawMatch()
        {
            float now = Time.unscaledTime;
            float pulse = feedback.Pulse(now, remaining);
            Color warning = Color.Lerp(Ember, Honey, pulse);
            Text(new Rect(63, 16, 500, 52), sudden ? "서든데스" : "애니멀 파이터", 28, sudden ? warning : Cream, true);
            int clockSize = sudden && remaining <= 10 ? 42 + Mathf.RoundToInt(3 * pulse) : 39;
            Text(new Rect(633, 9, 265, 65), string.Format("{0:00}:{1:00}", remaining / 60, remaining % 60), clockSize, sudden ? warning : Cream, true, TextAnchor.MiddleRight);
            Box(new Rect(field.x - 3, field.y - 3, field.width + 6, field.height + 6), sudden ? Color.Lerp(Signal, Ember, .35f + .5f * pulse) : Ink);
            GUI.DrawTexture(field, grass);
            foreach (var obstacle in obstacles)
            {
                Vector2 center = Point(obstacle.X, obstacle.Y);
                float side = obstacle.Size * field.width / 20f;
                var rect = new Rect(center.x - side / 2, center.y - side / 2, side, side);
                Box(new Rect(rect.x + 2, rect.yMax - 2, side - 4, 6), Opacity(Ink, .45f));
                GUI.DrawTexture(rect, crate);
            }
            if (safeRadius >= 0)
                Zone();
            foreach (var item in items)
            {
                if (!itemIcons.TryGetValue(item.Kind, out var icon))
                    continue;
                Vector2 pos = Point(item.X, item.Y);
                float lift = 2 * Mathf.Sin(4 * now + item.Id);
                Box(new Rect(pos.x - 12, pos.y + 14, 24, 4), Opacity(Ink, .55f));
                GUI.DrawTexture(new Rect(pos.x - 17, pos.y - 17 - lift, 34, 34), icon);
                Box(new Rect(pos.x + 12, pos.y - 18 - lift, 3, 7), Cream);
                Box(new Rect(pos.x + 10, pos.y - 16 - lift, 7, 3), Cream);
            }
            foreach (var p in players)
            {
                if (!p.Alive)
                    continue;
                Vector2 v = positions.TryGetValue(p.Id, out var interpolated) ? interpolated : new Vector2(p.X, p.Y);
                Vector2 center = Point(v.x, v.y);
                Box(new Rect(center.x - 15, center.y + 13, 30, 5), Pine);
                Texture2D sprite = foxes[ColorIndex(p.Id)];
                foreach (var impact in feedback.Impacts)
                    if (impact.Id == p.Id && impact.Age(now) < .10f)
                        sprite = hitFox;
                GUI.DrawTexture(new Rect(center.x - 21, center.y - 24, 42, 40), sprite);
                Vector2 dir = new Vector2(p.Dx, -p.Dy).normalized;
                Box(new Rect(center.x + dir.x * 21 - 2, center.y + dir.y * 21 - 2, 5, 5), p.Id == me ? Honey : Cream);
                Box(new Rect(center.x - 19, center.y - 32, 38, 5), Ink);
                Box(new Rect(center.x - 18, center.y - 31, 36 * Mathf.Clamp01(p.Hp / 100f), 3), p.Id == me ? Honey : Leaf);
                Text(new Rect(center.x - 90, center.y + 17, 180, 23), p.Name + (p.Id == me ? " · 나" : ""), 13, Cream, true, TextAnchor.MiddleCenter);
            }

            foreach (var b in bullets)
            {
                Vector2 v = Point(b.X, b.Y);
                float radius = b.Radius > 0 ? b.Radius * field.width / 20f : 7.5f;
                float diameter = 2 * radius;
                Box(new Rect(v.x - radius, v.y - radius, diameter, diameter), Ink);
                Box(new Rect(v.x - radius + 2, v.y - radius + 2, diameter - 4, diameter - 4), radius > 9 ? Ember : Honey);
                Box(new Rect(v.x - radius + 3, v.y - radius + 3, radius * .6f, 3), Cream);
            }

            DrawPickups(now);
            DrawImpacts(now);
            float intro = feedback.Intro(now);
            if (sudden && intro > 0)
            {
                Rect banner = new Rect(field.center.x - 134, field.y + 12, 268, 62);
                Box(banner, Opacity(Ink, intro * .94f));
                Box(new Rect(banner.x, banner.y, 5, banner.height), Opacity(Ember, intro));
                Box(new Rect(banner.xMax - 5, banner.y, 5, banner.height), Opacity(Ember, intro));
                Text(new Rect(banner.x, banner.y + 1, banner.width, 33), "서든데스", 24, Opacity(Honey, intro), true, TextAnchor.MiddleCenter);
                Text(new Rect(banner.x, banner.y + 31, banner.width, 26), "연사 속도 · 탄속 증가", 16, Opacity(Cream, intro), false, TextAnchor.MiddleCenter);
            }

            int alive = 0, hp = 0;
            foreach (var p in players)
            {
                if (p.Alive)
                    alive++;
                if (p.Id == me)
                {
                    hp = p.Hp;
                    if (p.Alive)
                        DrawBuffs(p);
                }
            }

            string status = hp > 0 ? "내 체력   " + hp : "탈락 · 관전 중";
            Text(new Rect(65, 592, 370, 36), status, 20, hp > 0 ? Cream : Honey, true);
            Text(new Rect(481, 592, 414, 36), "생존   " + alive + " / " + players.Length, 19, Fog, false, TextAnchor.MiddleRight);
        }

        void DrawBuffs(Player player)
        {
            int count = (player.SpeedTicks > 0 ? 1 : 0) + (player.RapidTicks > 0 ? 1 : 0)
                + (player.LargeTicks > 0 ? 1 : 0);
            float x = field.center.x - count * 77;
            DrawBuff("speed", player.SpeedTicks);
            DrawBuff("rapid", player.RapidTicks);
            DrawBuff("large", player.LargeTicks);

            void DrawBuff(string kind, int ticks)
            {
                if (ticks <= 0)
                    return;
                Color accent = Tint(ArenaTiles.Accent(kind));
                Box(new Rect(x, 594, 148, 34), Ink);
                GUI.DrawTexture(new Rect(x + 5, 598, 24, 24), itemIcons[kind]);
                Text(new Rect(x + 34, 594, 69, 31), ArenaTiles.Label(kind), 16, Cream, true);
                string remainingTime = (Mathf.CeilToInt(ticks / 3f) / 10f).ToString("0.0") + "초";
                Text(new Rect(x + 101, 594, 40, 31), remainingTime, 15, accent, true, TextAnchor.MiddleRight);
                Box(new Rect(x, 625, 148 * Mathf.Clamp01(ticks / Player.BuffDurationTicks), 3), accent);
                x += 154;
            }
        }

        void DrawPickups(float now)
        {
            foreach (var (item, started) in collected)
            {
                float age = now - started;
                float alpha = Mathf.Clamp01((.75f - age) / .25f);
                string message = item.Kind == "heal" ? "+" + item.Amount + " HP" : ArenaTiles.Label(item.Kind);
                Vector2 pos = Point(item.X, item.Y);
                float x = Mathf.Clamp(pos.x - 65, field.x, field.xMax - 130);
                float y = pos.y - 87 - 28 * age;
                if (pos.y - field.y < 110)
                    y = pos.y + 42 + 28 * age;
                Box(new Rect(x + 15, y, 100, 27), Opacity(Ink, .9f * alpha));
                Text(new Rect(x, y, 130, 27), message, 17, Opacity(Tint(ArenaTiles.Accent(item.Kind)), alpha), true, TextAnchor.MiddleCenter);
            }
        }

        static Color Opacity(Color color, float alpha)
        {
            color.a = Mathf.Clamp01(alpha);
            return color;
        }

        void DrawImpacts(float now)
        {
            float local = 0;
            foreach (var impact in feedback.Impacts)
            {
                float age = impact.Age(now);
                Vector2 center = Point(impact.X, impact.Y);
                Color tint = impact.Knockout ? Ember : Honey;
                if (impact.Id == me)
                    local = Mathf.Max(local, 1 - age / .24f);
                if (age < .29f)
                {
                    float travel = age / .29f;
                    float radius = Mathf.Lerp(8, impact.Knockout ? 45 : 32, travel);
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * Mathf.PI / 4;
                        Vector2 spark = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                        if (!field.Contains(spark)) continue;
                        float size = i % 2 == 0 ? 5 : 3;
                        Box(new Rect(spark.x - size / 2, spark.y - size / 2, size, size), Opacity(i % 2 == 0 ? tint : Cream, 1 - travel));
                    }
                }
                float alpha = Mathf.Clamp01((.6f - age) / .2f);
                float x = Mathf.Clamp(center.x - 45, field.x, field.xMax - 90);
                float y = Mathf.Clamp(center.y - 41 - 38 * age, field.y, field.yMax - 30);
                string number = "-" + impact.Damage;
                Text(new Rect(x + 1, y + 2, 90, 30), number, 21, Opacity(Ink, alpha), true, TextAnchor.MiddleCenter);
                Text(new Rect(x, y, 90, 30), number, 21, Opacity(tint, alpha), true, TextAnchor.MiddleCenter);
            }
            if (local <= 0) return;
            Color edge = Opacity(Ember, local);
            for (int i = 0; i < 4; i++)
            {
                bool right = i % 2 == 1, bottom = i >= 2;
                Box(new Rect(right ? field.xMax - 52 : field.x, bottom ? field.yMax - 4 : field.y, 52, 4), edge);
                Box(new Rect(right ? field.xMax - 4 : field.x, bottom ? field.yMax - 24 : field.y, 4, 24), edge);
            }
        }

        void Zone()
        {
            const int stripes = 48;
            float height = field.height / stripes;
            Color shade = new Color(.16f, .15f, .38f, .42f);
            for (int i = 0; i < stripes; i++)
            {
                float worldY = (i + .5f) * 12f / stripes - 6;
                float halfWidth = Mathf.Sqrt(Mathf.Max(0, safeRadius * safeRadius - worldY * worldY)) * field.width / 20f;
                float width = Mathf.Max(0, field.width / 2 - halfWidth);
                if (width <= 0)
                    continue;
                Box(new Rect(field.x, field.y + i * height, width, height + 1), shade);
                Box(new Rect(field.xMax - width, field.y + i * height, width, height + 1), shade);
            }
        }

        void DrawResult()
        {
            Title("경기 결과");
            string name = "";
            foreach (var score in scores)
                if (score.Rank == 1)
                {
                    name = score.Name;
                    break;
                }

            string heading = outcome == "DRAW" ? "무승부" : outcome == "VOID" ? "경기 무효" : name + " 승리";
            Text(new Rect(53, 117, 840, 75), heading, 47, Honey, true);
            Text(new Rect(60, 205, 380, 32), "순위      참가자", 17, Fog);
            Text(new Rect(445, 205, 439, 32), "처치         남은 체력        획득 점수", 16, Fog, false, TextAnchor.MiddleRight);
            for (int i = 0; i < scores.Length; i++)
            {
                var s = scores[i];
                float y = 246 + i * 51;
                Box(new Rect(54, y, 850, 45), Pine);
                Text(new Rect(65, y, 55, 45), s.Rank > 0 ? s.Rank + "위" : "—", 18, Cream, true);
                Text(new Rect(134, y, 368, 45), s.Name + (s.Id == me ? " (나)" : "") + (s.Left ? " · 이탈" : ""), 18, Cream);
                Text(new Rect(530, y, 86, 45), s.Kills.ToString(), 18, Cream, false, TextAnchor.MiddleRight);
                Text(new Rect(664, y, 84, 45), s.Hp.ToString(), 18, Cream, false, TextAnchor.MiddleRight);
                Text(new Rect(776, y, 107, 45), "+" + s.Points, 20, Leaf, true, TextAnchor.MiddleRight);
            }

            if (Button(new Rect(551, 516, 353, 57), "대기실로"))
            {
                page = Page.Lobby;
                note = "";
            }

            Controls();
        }
    }
}
