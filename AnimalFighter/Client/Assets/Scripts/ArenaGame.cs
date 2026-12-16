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
        LobbyMaps maps = new LobbyMaps(null);
        string nickname, host, note = "", token, matchId, outcome;
        string loginId = "", password = "";
        EntryMode mode;
        bool profileOpen;
        Packet profile;
        readonly LobbyProfile board = new LobbyProfile();
        int me, required = 2, capacity = 4, lastTick = -1, sequence, remaining = 120, tcpPort, udpPort;
        bool connecting, sudden, readyPending, startCancelled;
        float nextInput, safeRadius = -1;
        float resultAt = -1, resultStarted;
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
        Texture2D grass, crate, guardRing, arrow;
        Texture2D yard, warningLane;
        readonly Texture2D[] cars = new Texture2D[RailwayArt.CarKinds];
        Texture2D grassland;
        Texture2D water;
        readonly Texture2D[] tiles = new Texture2D[5];
        IceView ice;
        readonly StormLayer storm = new StormLayer();
        readonly Color32[] stormColors = new Color32[StormLayer.Width * StormLayer.Height];
        Texture2D stormImage;
        string mapId;
        TrainView train;
        readonly Texture2D[] scarves = new Texture2D[4];
        readonly PlayerTags tags = new PlayerTags();
        AudioSource hitAudio;
        AudioClip knockoutClip;
        readonly Dictionary<string, Texture2D> characters = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, Texture2D> hitSprites = new Dictionary<string, Texture2D>();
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
            knockoutClip = Resources.Load<AudioClip>("Knockout");
            nickname = Arg("-nick", "여우" + Guid.NewGuid().ToString("N").Substring(0, 4));
            host = Arg("-host", "127.0.0.1");
            if (!int.TryParse(Arg("-tcp", "7777"), out tcpPort))
                tcpPort = 7777;
            if (!int.TryParse(Arg("-udp", "7778"), out udpPort))
                udpPort = 7778;
            grass = Meadow();
            grassland = PixelImage(FieldArt.Grassland());
            water = PixelImage(IceArt.Water());
            for (int i = 0; i < tiles.Length; i++) tiles[i] = PixelImage(IceArt.Tile(i));
            stormImage = new Texture2D(StormLayer.Width, StormLayer.Height, TextureFormat.RGBA32, false);
            stormImage.filterMode = FilterMode.Point;
            yard = PixelImage(RailwayArt.Yard());
            warningLane = PixelImage(RailwayArt.WarningLane());
            for (int i = 0; i < cars.Length; i++)
                cars[i] = PixelImage(RailwayArt.Car(i));
            crate = Tile(ArenaTiles.Crate);
            foreach (string kind in new[] { "heal", "speed", "rapid", "large" })
                itemIcons.Add(kind, Tile(ArenaTiles.Icon(kind)));
            guardRing = GuardRing();
            arrow = Tile(ArenaTiles.LocalArrow);
            for (int i = 0; i < scarves.Length; i++)
                scarves[i] = Tile(ArenaTiles.Scarf(i + 1));
            foreach (string id in CharacterArt.Ids)
            {
                characters.Add(id, CharacterSprite(id));
                hitSprites.Add(id, CharacterSprite(id, true));
            }
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Segoe UI", "Arial" }, 24);
        }

        void Join()
        {
            if ((mode != EntryMode.Login && string.IsNullOrWhiteSpace(nickname)) ||
                (mode == EntryMode.Guest && string.IsNullOrWhiteSpace(host)))
            {
                note = "닉네임과 접속 정보를 확인하세요.";
                return;
            }
            net?.Dispose();
            net = new ArenaConnection();
            note = "서버에 연결 중…";
            connecting = true;
            _ = net.Join(host.Trim(), tcpPort, udpPort, nickname.Trim(), mode, loginId, password);
            password = "";
        }

        void Leave(string reason)
        {
            startCancelled = false;
            profileOpen = false;
            profile = null;
            net?.Dispose();
            net = null;
            me = 0;
            maps.Close();
            room = Array.Empty<Player>();
            connecting = false;
            readyPending = false;
            feedback.Reset();
            collected.Clear();
            resultAt = -1;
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
            if (page == Page.Lobby && profileOpen && profile != null) board.Refresh(net, now);
            feedback.Prune(now);
            for (int i = collected.Count - 1; i >= 0; i--)
                if (now - collected[i].Started >= .75f)
                    collected.RemoveAt(i);
            if (resultAt >= 0)
            {
                if (now >= resultAt)
                {
                    resultStarted = now;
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
                    train = state.Train;
                    ice = state.Ice;
                }
            }

            if (page != Page.Play)
                return;
            foreach (var p in players)
            {
                Vector2 target = new Vector2(p.X, p.Y);
                positions[p.Id] = positions.TryGetValue(p.Id, out var old) ? Vector2.Lerp(old, target, 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime)) : target;
            }

            if (feedback.Countdown > 0 || Time.unscaledTime < nextInput)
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
                    if (!string.IsNullOrEmpty(packet.Name)) nickname = packet.Name;
                    me = packet.Id;
                    token = packet.Token;
                    maps = new LobbyMaps(packet.Maps);
                    page = Page.Lobby;
                    connecting = false;
                    note = "";
                    break;
                case "profile":
                    if (profileOpen) profile = packet;
                    break;
                case "timeline":
                    board.Receive(packet);
                    break;
                case "room":
                    room = packet.Players ?? Array.Empty<Player>();
                    maps.Sync(packet, me);
                    required = packet.Required;
                    capacity = Mathf.Max(required, packet.Capacity);
                    readyPending = false;
                    if (!startCancelled) note = "";
                    startCancelled = false;
                    break;
                case "cancelStart":
                    if (page != Page.Play || packet.MatchId != matchId || feedback.Countdown == 0) return;
                    page = Page.Lobby;
                    startCancelled = true;
                    note = packet.Message;
                    feedback.Reset();
                    break;
                case "countdown":
                case "start":
                    profileOpen = false;
                    maps.Close();
                    matchId = packet.MatchId;
                    mapId = packet.MapId;
                    train = null;
                    ice = packet.Ice;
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
                    feedback.Reset(packet.Countdown, Time.unscaledTime);
                    resultAt = -1;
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
                        packet.Tick <= lastHitTick || packet.Hits == null)
                        return;
                    lastHitTick = packet.Tick;
                    bool scored = feedback.Record(packet, players, me, Time.unscaledTime);
                    if (Application.isFocused)
                    {
                        if (scored && knockoutClip != null) hitAudio.PlayOneShot(knockoutClip);
                        else if (packet.Hits.Length > 0 && hitAudio.clip != null) hitAudio.Play();
                    }
                    break;
                case "end":
                    if (packet.MatchId != matchId || page != Page.Play)
                        return;
                    scores = packet.Results ?? Array.Empty<Score>();
                    ice = packet.Ice;
                    safeRadius = packet.SafeRadius;
                    remaining = packet.Remaining;
                    outcome = packet.Outcome;
                    if (Time.unscaledTime < feedback.ShowUntil)
                    {
                        foreach (var score in scores)
                        {
                            var player = Array.Find(players, p => p.Id == score.Id);
                            if (player == null) continue;
                            player.Hp = score.Hp;
                            player.Alive = score.Hp > 0 && !score.Left;
                        }
                        resultAt = (float)feedback.ShowUntil;
                    }
                    else
                    {
                        resultStarted = Time.unscaledTime;
                        page = Page.Result;
                    }
                    break;
                case "error":
                    if (me == 0)
                        Leave(packet.Message);
                    else
                    {
                        readyPending = false;
                        maps.Close();
                        note = packet.Message;
                    }

                    break;
            }
        }

        void OnDestroy()
        {
            net?.Dispose();
            Destroy(grass);
            Destroy(yard);
            Destroy(grassland);
            Destroy(water);
            foreach (var tile in tiles) Destroy(tile);
            Destroy(stormImage);
            Destroy(warningLane);
            foreach (var car in cars) Destroy(car);
            Destroy(crate);
            Destroy(guardRing);
            Destroy(arrow);
            foreach (var scarf in scarves)
                Destroy(scarf);
            foreach (var icon in itemIcons.Values)
                Destroy(icon);
            foreach (var icon in characters.Values)
                Destroy(icon);
            foreach (var icon in hitSprites.Values)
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
            GUI.DrawTexture(new Rect(137, 225, 232, 218), characters["fox"], ScaleMode.ScaleToFit);
            Text(new Rect(76, 462, 356, 48), "마지막까지 살아남으세요", 23, Cream, true, TextAnchor.MiddleCenter);
            for (int i = 0; i < 3; i++)
            {
                string label = i == 0 ? "게스트" : i == 1 ? "로그인" : "회원가입";
                var rect = new Rect(501 + 135 * i, 140, 127, 45);
                if (mode == (EntryMode)i)
                {
                    Box(rect, Leaf);
                    Text(rect, label, 21, Ink, true, TextAnchor.MiddleCenter);
                }
                else if (Button(rect, label, !connecting))
                {
                    mode = (EntryMode)i;
                    note = password = "";
                    GUI.FocusControl(null);
                }
            }
            bool guest = mode == EntryMode.Guest;
            if (guest)
            {
                Text(new Rect(504, 213, 340, 25), "닉네임", 16, Fog);
                nickname = GUI.TextField(new Rect(501, 246, 398, 48), nickname, 20, edit);
                Text(new Rect(504, 312, 340, 25), "서버 주소", 16, Fog);
                host = GUI.TextField(new Rect(501, 345, 398, 48), host, 128, edit);
            }
            else
            {
                Text(new Rect(504, 192, 395, 25), "아이디   영문·숫자·밑줄 3~24자", 16, Fog);
                loginId = GUI.TextField(new Rect(501, 220, 398, 41), loginId, 24, edit);
                Text(new Rect(504, 268, 395, 25), "비밀번호   8~64자", 16, Fog);
                password = GUI.PasswordField(new Rect(501, 296, 398, 41), password, '*', 64, edit);
                if (mode == EntryMode.Register)
                {
                    Text(new Rect(504, 344, 395, 25), "닉네임", 16, Fog);
                    nickname = GUI.TextField(new Rect(501, 372, 398, 41), nickname, 20, edit);
                }
            }
            string action = guest ? "입장하기" : mode == EntryMode.Login ? "로그인 후 입장" : "가입 후 입장";
            if (Button(new Rect(501, 428, 398, 58), connecting ? "연결 중…" : action, !connecting))
                Join();
            string hint = guest ? "게스트 전적은 닉네임별로 기록됩니다." : "같은 PC의 서버에 접속합니다.  127.0.0.1";
            Text(new Rect(501, 495, 401, 68), note.Length > 0 ? note : hint, 15, note.Length > 0 ? Honey : Fog);
            Controls();
        }

        void Controls() => Text(new Rect(52, 590, 854, 43), "WASD / 방향키    이동·조준         SPACE    기본 공격", 16, Fog);
        void DrawAvatar(Rect rect, Texture2D sprite, int slot)
        {
            GUI.DrawTexture(rect, sprite);
            if (slot >= 1 && slot <= scarves.Length)
                GUI.DrawTexture(rect, scarves[slot - 1]);
        }

        void DrawNumber(int slot, float x, float y, int size)
        {
            Box(new Rect(x, y, size, size), PlayerColor(slot));
            Text(new Rect(x - 2, y - 1, size + 4, size + 1), slot.ToString(), size <= 19 ? 14 : 16, Ink, true, TextAnchor.MiddleCenter);
        }

        void DrawCharacters(Player mine)
        {
            bool mineReady = mine != null && mine.Ready;
            bool canChoose = mine != null && !mineReady && !readyPending;
            string selected = CharacterId(mine?.Character);
            for (int i = 0; i < CharacterArt.Ids.Length; i++)
            {
                string id = CharacterArt.Ids[i];
                var card = new Rect(54 + i * 216, 119, 204, 113);
                bool active = id == selected;
                bool hover = canChoose && card.Contains(Event.current.mousePosition);
                Box(card, active ? Honey : hover ? Fog : Moss);
                Box(new Rect(card.x + 3, card.y + 3, card.width - 6, card.height - 6), active ? Pine : Ink);
                DrawAvatar(new Rect(card.center.x - 26, card.y + 4, 52, 52), characters[id], mine?.Slot ?? 0);
                Text(new Rect(card.x + 5, card.y + 54, 194, 28), CharacterArt.Label(id), 20, active ? Honey : Cream, true, TextAnchor.MiddleCenter);
                Text(new Rect(card.x + 5, card.y + 82, 194, 25), CharacterArt.Brief(id), 15, Fog, false, TextAnchor.MiddleCenter);
                if (active)
                    Text(new Rect(card.xMax - 64, card.y + 6, 57, 24), mineReady ? "확정" : "선택", 14, Honey, true, TextAnchor.MiddleCenter);
                if (canChoose && !active && GUI.Button(card, GUIContent.none, GUIStyle.none))
                    _ = net.Send(new Packet { Type = "select", Character = id });
            }
            Text(new Rect(55, 236, 850, 37), CharacterArt.Description(selected), 17, Cream, false, TextAnchor.MiddleCenter);
        }

        void DrawMaps(Player mine)
        {
            for (int i = 0; i < maps.Options.Length; i++)
            {
                var option = maps.Options[i];
                float x = 55 + 432 * (i % 2), y = 119 + 187 * (i / 2);
                Box(new Rect(x, y, 418, 128), Pine);
                var preview = new Rect(x + 10, y + 10, 180, 108);
                DrawField(preview, option.Obstacles, option.Id, IceArt.Preview);
                if (option.Id == RailwayArt.MapId) DrawTrain(preview, RailwayArt.Preview);
                if (option.Id == FieldArt.Storm) DrawStorm(preview, 4);
                var info = option.Description;
                Text(new Rect(x + 205, y + 6, 205, 31), option.Name, 21, Cream, true);
                Text(new Rect(x + 205, y + 40, 205, 24), info.Rule, 16, Fog);
                Text(new Rect(x + 205, y + 67, 205, 24), info.Danger, 16, option.Id == "plain" ? Fog : Honey);
                Text(new Rect(x + 205, y + 94, 205, 24), info.Detail, 16, Fog);
                if (Button(new Rect(x, y + 128, 418, 44), option.Name + " 선택", maps.CanChoose(mine) && !readyPending))
                    _ = net.Send(maps.Select(option));
            }
        }

        void LoadProfile()
        {
            board.Close();
            profileOpen = true;
            profile = null;
            board.Refresh(net, Time.unscaledTime, true);
        }

        void DrawProfile()
        {
            board.Draw(profile, maps.Options,
                (value, x, y, w, h, size, tone, bold) => Text(new Rect(x, y, w, h), value, size, tone switch
                {
                    LobbyProfile.Tone.Gold => Honey, LobbyProfile.Tone.Green => Leaf,
                    LobbyProfile.Tone.Subtle => Fog, _ => Cream
                }, bold),
                (x, y, w, h, dark) => Box(new Rect(x, y, w, h), dark ? Ink : Pine));
            if (Button(new Rect(61, 509, 163, 52), "대기실로")) profileOpen = false;
            if (board.ShowingDetail)
            {
                if (Button(new Rect(246, 509, 110, 52), "이전", board.HasPrevious)) board.Previous();
                if (Button(new Rect(467, 509, 110, 52), "다음", board.HasNext)) board.Next();
                if (Button(new Rect(608, 509, 288, 52), "목록으로")) board.Close();
                return;
            }
            for (int i = 0; i < (profile?.Recent?.Length ?? 0); i++)
                if (Button(new Rect(807, 102 + 82 * i, 78, 44), "기록")) _ = net.Send(board.Open(profile.Recent[i]));
            if (Button(new Rect(556, 509, 340, 52), "새로고침", profile != null)) LoadProfile();
        }

        void DrawLobby()
        {
            if (profileOpen)
            {
                DrawProfile();
                return;
            }
            var mine = Array.Find(room, p => p.Id == me);
            bool mineReady = mine != null && mine.Ready;
            Title($"대기실   /   {room.Length}명 입장 · 정원 {capacity}명");
            Text(new Rect(460, 76, 446, 33), $"{required}명 이상 모여 모두 준비하면 시작합니다.", 17, Fog, false, TextAnchor.MiddleRight);
            if (maps.Current != null)
            {
                Text(new Rect(478, 28, 75, 46), "현재 맵", 17, Fog, true);
                Text(new Rect(553, 28, 125, 46), maps.Current.Name, 22, Cream, true);
                if (maps.Confirmed) Text(new Rect(680, 28, 65, 46), "확정", 17, Leaf, true);
                if (me == maps.HostId && Button(new Rect(755, 28, 150, 46), maps.Open ? "닫기" : "맵 선택", maps.CanChoose(mine) && !readyPending))
                    maps.Toggle(mine);
            }
            if (maps.Open) DrawMaps(mine);
            else DrawCharacters(mine);
            for (int i = 0; !maps.Open && i < capacity; i++)
            {
                float y = 280 + i * 49;
                Rect row = new Rect(55, y, 850, 43);
                Box(row, Pine);
                if (i >= room.Length)
                {
                    Text(new Rect(80, y, 620, 43), "입장 대기", 17, Fog);
                    continue;
                }

                var p = room[i];
                string character = CharacterId(p.Character);
                DrawNumber(p.Slot, 68, y + 9, 25);
                DrawAvatar(new Rect(104, y + 2, 39, 39), characters[character], p.Slot);
                Text(new Rect(155, y, 330, 43), p.Name + (p.Id == me ? "  (나)" : ""), 19, p.Id == me ? Honey : Cream, true);
                if (p.Id == maps.HostId)
                    Text(new Rect(490, y, 74, 43), "방장", 17, Honey, true, TextAnchor.MiddleCenter);
                Text(new Rect(591, y, 130, 43), CharacterArt.Label(character), 17, PlayerColor(p.Slot));
                Text(new Rect(724, y, 156, 43), p.Ready ? "준비 완료" : "준비 중", 17, p.Ready ? Leaf : Fog, false, TextAnchor.MiddleRight);
            }

            if (Button(new Rect(552, 498, 354, 57), mineReady ? "준비 취소" : "준비하기", mine != null && !readyPending && !maps.Open))
            {
                readyPending = true;
                _ = net.Send(new Packet { Type = "ready", Ready = !mineReady });
            }

            if (Button(new Rect(55, 498, 145, 57), "나가기"))
                Leave("");
            if (!maps.Open && Button(new Rect(216, 498, 163, 57), "랭킹 · 전적")) LoadProfile();
            Text(new Rect(385, 495, 162, 62), note, 14, Honey);
            string hint = maps.Open ? "맵을 바꾸면 참가자 전원이 다시 준비해야 합니다." : maps.Current?.Hint;
            if (hint != null)
                Text(new Rect(52, 590, 854, 43), hint, 16, Fog);
            else Controls();
        }

        string CharacterId(string id) => id != null && characters.ContainsKey(id) ? id : "fox";
        Vector2 Point(float x, float y) => Point(field, x, y);
        static Vector2 Point(Rect area, float x, float y) => new Vector2(area.center.x + x * area.width / 20f, area.center.y - y * area.height / 12f);
        void DrawField(Rect area, Obstacle[] boxes, string fieldId, IceView floor)
        {
            if (fieldId == IceArt.MapId && floor != null)
            {
                GUI.DrawTexture(area, water);
                float width = area.width / 5, height = area.height / 3;
                bool flash = floor != IceArt.Preview && (int)(Time.unscaledTime * 5) % 2 == 0;
                for (int i = 0; i < 15; i++)
                {
                    if (floor.IsWater(i)) continue;
                    var tile = new Rect(area.x + i % 5 * width, area.y + i / 5 * height, width, height);
                    GUI.DrawTexture(tile, tiles[floor.Tile(i, flash)]);
                }
                return;
            }
            GUI.DrawTexture(area, fieldId == RailwayArt.MapId ? yard : fieldId == FieldArt.Storm ? grassland : grass);
            foreach (var obstacle in boxes)
            {
                Vector2 center = Point(area, obstacle.X, obstacle.Y);
                float side = obstacle.Size * area.width / 20f;
                var rect = new Rect(center.x - side / 2, center.y - side / 2, side, side);
                Box(new Rect(rect.x + 2, rect.yMax - 2, side - 4, 6), Opacity(Ink, .45f));
                GUI.DrawTexture(rect, crate);
            }
        }

        void DrawTrain(Rect area, TrainView pass)
        {
            float unit = area.width / 20;
            if (pass.Warning > 0)
            {
                var path = new Rect(area.x, area.center.y - 1.25f * unit, area.width, 2.5f * unit);
                Box(path, new Color(.95f, .13f, .09f, .60f + .14f * Mathf.Sin(Time.unscaledTime * 12)));
                GUI.DrawTexture(path, warningLane);
                return;
            }
            GUI.BeginGroup(area);
            float height = pass.HalfHeight * 2 * unit;
            foreach (var car in RailwayArt.Cars(pass))
                GUI.DrawTexture(new Rect((car.Left + 10) * unit, (area.height - height) / 2, car.Width * unit, height), cars[car.Kind]);
            GUI.EndGroup();
        }

        void DrawStorm(Rect area, float radius)
        {
            if (storm.Update(radius))
            {
                for (int y = 0; y < StormLayer.Height; y++)
                for (int x = 0; x < StormLayer.Width; x++)
                {
                    int c = storm.Pixels[y * StormLayer.Width + x];
                    int index = (StormLayer.Height - y - 1) * StormLayer.Width + x;
                    stormColors[index] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)(c >> 24));
                }
                stormImage.SetPixels32(stormColors);
                stormImage.Apply(false, false);
            }
            GUI.DrawTexture(area, stormImage);
        }

        void DrawMatch()
        {
            var ui = RoundUI();
            float now = Time.unscaledTime;
            float pulse = feedback.Pulse(now, remaining);
            Color warning = Color.Lerp(Ember, Honey, pulse);
            string title = mapId == "plain" ? "애니멀 파이터" : maps.Current?.Name;
            Text(new Rect(63, 16, 290, 52), sudden ? "서든데스" : title, 28, sudden ? warning : Cream, true);
            int clockSize = sudden && remaining <= 10 ? 42 + Mathf.RoundToInt(3 * pulse) : 39;
            Text(new Rect(633, 9, 265, 65), string.Format("{0:00}:{1:00}", remaining / 60, remaining % 60), clockSize, sudden ? warning : Cream, true, TextAnchor.MiddleRight);
            Box(new Rect(field.x - 3, field.y - 3, field.width + 6, field.height + 6), sudden ? Color.Lerp(Signal, Ember, .35f + .5f * pulse) : Ink);
            var mine = Array.Find(players, p => p.Id == me);
            DrawField(field, obstacles, mapId, ice);
            if (mapId == IceArt.MapId && ice != null)
            {
                var bar = new Rect(320, 17, 320, 46);
                Box(bar, ice.Warning > 0 ? Tint(0xB9331F) : Tint(0x205776));
                Text(bar, ice.Label(remaining), 20, Color.white, true, TextAnchor.MiddleCenter);
            }
            if (mapId == RailwayArt.MapId && train?.Visible == true)
            {
                DrawTrain(field, train);
                bool incoming = train.Warning > 0;
                var statusBar = new Rect(354, 17, 252, 46);
                Box(statusBar, incoming ? new Color32(177, 41, 31, 255) : Pine);
                Text(statusBar, incoming ? $"열차 진입 {train.Warning}초 전" : "열차 통과 중",
                    22, incoming ? Color.white : Honey, true, TextAnchor.MiddleCenter);
            }
            if (mapId == FieldArt.Storm && safeRadius >= 0)
            {
                DrawStorm(field, safeRadius);
                bool outside = FieldArt.Outside(mine, safeRadius);
                var bar = new Rect(310, 17, 340, 46);
                Box(bar, outside ? Tint(0x9C3958) : Tint(0x4E3A76));
                Text(bar, FieldArt.StormLabel(safeRadius, remaining, outside), 20, Color.white, true, TextAnchor.MiddleCenter);
            }
            ui.DrawNotices(feedback, now);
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
            tags.Clear();
            label.fontSize = 14;
            label.fontStyle = FontStyle.Bold;
            foreach (var p in players)
                if (p.Alive && p.Id != me) DrawFighter(p);
            if (mine?.Alive == true) DrawFighter(mine);
            DrawTags();

            void DrawFighter(Player p)
            {
                Vector2 v = positions.TryGetValue(p.Id, out var interpolated) ? interpolated : new Vector2(p.X, p.Y);
                Vector2 center = Point(v.x, v.y);
                Box(new Rect(center.x - 15, center.y + 13, 30, 5), Pine);
                string character = CharacterId(p.Character);
                Texture2D sprite = characters[character];
                foreach (var impact in feedback.Impacts)
                    if (impact.Id == p.Id && impact.Age(now) < .10f)
                        sprite = hitSprites[character];
                if (p.Guarded)
                    GUI.DrawTexture(new Rect(center.x - 29, center.y - 32, 58, 58), guardRing);
                DrawAvatar(new Rect(center.x - 22, center.y - 25, 44, 44), sprite, p.Slot);
                Vector2 dir = new Vector2(p.Dx, -p.Dy).normalized;
                Box(new Rect(center.x + dir.x * 21 - 2, center.y + dir.y * 21 - 2, 5, 5), p.Id == me ? Honey : Cream);
                if (resultAt < 0) ui.Flash(p, center.x, center.y, lastTick);
                Box(new Rect(center.x - 19, center.y - 32, 38, 5), Ink);
                Box(new Rect(center.x - 18, center.y - 31, 36 * Mathf.Clamp01(p.Hp / 100f), 3), PlayerColor(p.Slot));
                tags.Add(p, p.Id == me, center.x, center.y, label.CalcSize(new GUIContent(p.Name)).x);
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
            foreach (var notice in feedback.Notices)
            {
                var at = Point(notice.Event.X, notice.Event.Y);
                ui.Burst(notice, now, at.x, at.y);
            }
            DrawImpacts(now, ui);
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

            int hp = mine?.Hp ?? 0;
            if (mine?.Alive == true) DrawBuffs(mine);
            string status = resultAt >= 0 ? "경기 종료" : hp > 0 ? "내 체력   " + hp : "탈락 · 관전 중";
            Text(new Rect(65, 592, 370, 36), status, 20, hp > 0 ? Cream : Honey, true);
            Text(new Rect(800, 590, 106, 44), "생존  " + tags.Count + "/" + players.Length, 17, Fog, true, TextAnchor.MiddleCenter);
            ui.Hud(feedback, mine?.Kills ?? 0, now);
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

        void DrawTags()
        {
            tags.Arrange(field.x + 2, field.y + 2, field.xMax - 2, field.yMax - 2);
            for (int i = 0; i < tags.Count; i++)
            {
                var tag = tags[i];
                if (tag.Mine)
                    GUI.DrawTexture(new Rect(tag.X - 12, tag.Y - 50, 24, 14), arrow);
                Box(new Rect(tag.Left, tag.Top, tag.Width, PlayerTags.Height), Ink);
                DrawNumber(tag.Player.Slot, tag.Left + 1, tag.Top + 1, 19);
                Text(new Rect(tag.Left + 25, tag.Top - 1, tag.Width - 28, 22), tag.Player.Name, 14, tag.Mine ? Honey : Cream, true);
            }
        }

        void DrawImpacts(float now, RoundDisplay ui)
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
                float offset = impact.Id == me ? (center.x > field.xMax - 80 ? -39 : 39) : 0;
                float x = Mathf.Clamp(center.x + offset - 45, field.x, field.xMax - 90);
                float y = Mathf.Clamp(center.y - 61 - 38 * age, field.y, field.yMax - 30);
                string number = "-" + impact.Damage;
                Text(new Rect(x + 1, y + 2, 90, 30), number, 21, Opacity(Ink, alpha), true, TextAnchor.MiddleCenter);
                Text(new Rect(x, y, 90, 30), number, 21, Opacity(tint, alpha), true, TextAnchor.MiddleCenter);
                if (impact.MyHit) ui.HitMarker(center.x, center.y, age, impact.Knockout);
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

        RoundDisplay RoundUI() => new RoundDisplay(
            (x, y, w, h, rgb, alpha) => Box(new Rect(x, y, w, h), Opacity(Tint(rgb), alpha)),
            (value, x, y, w, h, size, rgb, bold, center, alpha) =>
                Text(new Rect(x, y, w, h), value, size, Opacity(Tint(rgb), alpha), bold,
                    center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft),
            (s, x, y, size) => DrawAvatar(new Rect(x, y, size, size), characters[CharacterId(s.Character)], s.Slot));

        void DrawResult()
        {
            RoundUI().Results(scores, me, outcome, feedback, Time.unscaledTime, resultStarted);
            if (Button(new Rect(556, 509, 340, 52), "대기실로"))
            {
                page = Page.Lobby;
                note = "";
            }
        }
    }
}
