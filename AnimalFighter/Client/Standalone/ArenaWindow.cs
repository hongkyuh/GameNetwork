using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Media;
using System.Runtime.InteropServices;

namespace AnimalFighter.Client;

sealed class ArenaWindow : Form
{
    enum View
    {
        Connect,
        Lobby,
        Game,
        Result
    }

    const int WidthUnits = 960, HeightUnits = 640;
    static readonly Color Night = Color.FromArgb(22, 48, 42);
    static readonly Color Pine = Color.FromArgb(39, 70, 59);
    static readonly Color Cream = Color.FromArgb(252, 238, 201);
    static readonly Color Fog = Color.FromArgb(192, 208, 184);
    static readonly Color Gold = Color.FromArgb(255, 190, 83);
    static readonly Color Leaf = Color.FromArgb(174, 223, 126);
    static readonly Color Ink = Color.FromArgb(17, 38, 34);
    static readonly Color Ember = Color.FromArgb(243, 110, 74);
    static Color PlayerColor(int slot) => TileColor(ArenaTiles.PlayerColor(slot));
    static readonly RectangleF Field = new RectangleF(61, 82, 838, 503);
    readonly TextBox nickname = new(), host = new(), loginId = new(), password = new();
    readonly Button primary = new(), leave = new(), mapMenu = new(), ranking = new();
    readonly Button[] modes = { new() { Text = "게스트" }, new() { Text = "로그인" }, new() { Text = "회원가입" } };
    EntryMode mode;
    bool profileOpen;
    Packet profile;
    readonly LobbyProfile board = new();
    readonly Button previous = new() { Text = "이전" }, next = new() { Text = "다음" };
    readonly Button[] details = Enumerable.Range(0, 5).Select(_ => new Button { Text = "기록" }).ToArray();
    readonly Button[] choices = new Button[CharacterArt.Ids.Length];
    readonly List<Button> mapButtons = new();
    LobbyMaps maps = new(null);
    readonly System.Windows.Forms.Timer clock = new()
    {
        Interval = 15
    };
    readonly Stopwatch elapsed = Stopwatch.StartNew();
    readonly HashSet<Keys> held = new();
    readonly Dictionary<int, PointF> positions = new();
    readonly Dictionary<(int, bool), Font> fonts = new();
    readonly Bitmap terrain = CreateTerrain();
    readonly Bitmap yard = PixelImage(RailwayArt.Yard());
    readonly Bitmap warningLane = PixelImage(RailwayArt.WarningLane());
    readonly Bitmap[] cars = Enumerable.Range(0, RailwayArt.CarKinds).Select(i => PixelImage(RailwayArt.Car(i))).ToArray();
    readonly Bitmap grassland = PixelImage(FieldArt.Grassland());
    readonly Bitmap water = PixelImage(IceArt.Water());
    readonly Bitmap[] tiles = Enumerable.Range(0, 5).Select(i => PixelImage(IceArt.Tile(i))).ToArray();
    IceView ice;
    readonly StormLayer storm = new();
    readonly Bitmap stormImage = new(StormLayer.Width, StormLayer.Height, PixelFormat.Format32bppArgb);
    string mapId;
    TrainView train;
    readonly Bitmap crate = CreateTile(ArenaTiles.Crate);
    readonly Bitmap arrow = CreateTile(ArenaTiles.LocalArrow);
    readonly Bitmap[] scarves = Enumerable.Range(1, 4).Select(slot => CreateTile(ArenaTiles.Scarf(slot))).ToArray();
    readonly PlayerTags tags = new();
    readonly Dictionary<string, Bitmap> itemIcons = new[] { "heal", "speed", "rapid", "large" }
        .ToDictionary(kind => kind, kind => CreateTile(ArenaTiles.Icon(kind)));
    readonly List<(PickupEvent Event, double Time)> collected = new();
    readonly Dictionary<string, Bitmap> portraits = CharacterArt.Ids.ToDictionary(key => key, key => CreatePortrait(key, false));
    readonly Dictionary<string, Bitmap> flashes = CharacterArt.Ids.ToDictionary(key => key, key => CreatePortrait(key, true));
    readonly CombatFeedback feedback = new CombatFeedback();
    readonly Stream hitAudio = typeof(ArenaWindow).Assembly.GetManifestResourceStream("AnimalFighter.Hit.wav");
    readonly Stream knockoutAudio = typeof(ArenaWindow).Assembly.GetManifestResourceStream("AnimalFighter.Knockout.wav");
    readonly SoundPlayer hitSound, knockoutSound;
    readonly StringFormat center = new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center,
        FormatFlags = StringFormatFlags.NoWrap
    };
    readonly StringFormat left = new()
    {
        Alignment = StringAlignment.Near,
        LineAlignment = StringAlignment.Center,
        FormatFlags = StringFormatFlags.NoWrap,
        Trimming = StringTrimming.EllipsisCharacter
    };
    readonly int tcpPort, udpPort;
    View view;
    ArenaConnection connection;
    Player[] room = Array.Empty<Player>(), fighters = Array.Empty<Player>();
    Bullet[] bullets = Array.Empty<Bullet>();
    Obstacle[] obstacles = Array.Empty<Obstacle>();
    Pickup[] items = Array.Empty<Pickup>();
    Score[] scores = Array.Empty<Score>();
    string matchId, token, outcome, notice = "";
    int id, required = 2, capacity = 4, sequence, tick = -1, remaining;
    bool connecting, sudden;
    bool? pendingReady;
    string pendingCharacter;
    Player LocalMember => Array.Find(room, member => member.Id == id);
    bool AwaitingReply => pendingReady.HasValue || pendingCharacter != null || maps.Pending;
    float safeRadius = -1;
    long nextSend, previousFrame;
    int lastHitTick = -1;
    int lastPickupTick = -1;
    double showResultAt, resultStarted;
    double Now => elapsed.Elapsed.TotalSeconds;
    float ScaleFactor => Math.Min(ClientSize.Width / (float)WidthUnits, ClientSize.Height / (float)HeightUnits);

    float OffsetX => (ClientSize.Width - ScaleFactor * WidthUnits) / 2;

    float OffsetY => (ClientSize.Height - ScaleFactor * HeightUnits) / 2;

    public ArenaWindow(string[] args)
    {
        if (hitAudio != null)
            hitSound = new SoundPlayer(hitAudio);
        if (knockoutAudio != null)
            knockoutSound = new SoundPlayer(knockoutAudio);
        string Arg(string key, string fallback)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        int Port(string key, int fallback) => int.TryParse(Arg(key, ""), out int p) && p > 0 && p <= 65535 ? p : fallback;
        tcpPort = Port("-tcp", 7777);
        udpPort = Port("-udp", 7778);
        BackColor = Night;
        DoubleBuffered = true;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        Text = "Animal Fighter";
        AccessibleName = "애니멀 파이터";
        ClientSize = new Size(840, 560);
        MinimumSize = new Size(550, 400);
        DimensionField(nickname, "닉네임", 20, Arg("-nick", "여우" + Guid.NewGuid().ToString("N")[..4]));
        DimensionField(host, "서버 주소", 128, Arg("-host", "127.0.0.1"));
        DimensionField(loginId, "아이디", 24, "");
        DimensionField(password, "비밀번호", 64, "");
        password.UseSystemPasswordChar = true;
        for (int i = 0; i < modes.Length; i++)
        {
            var entry = (EntryMode)i;
            modes[i].Click += (_, _) =>
            {
                mode = entry;
                password.Clear();
                notice = "";
                LayoutScreen();
                ActiveControl = mode == EntryMode.Guest ? nickname : loginId;
            };
        }
        foreach (var button in new[] { primary, leave, mapMenu, ranking, previous, next }.Concat(modes).Concat(details))
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Gold;
            button.ForeColor = Ink;
            button.Cursor = Cursors.Hand;
        }

        Controls.AddRange(new Control[] { loginId, password, nickname, host, primary, leave, mapMenu, ranking });
        Controls.AddRange(modes);
        Controls.AddRange(details);
        Controls.AddRange(new Control[] { previous, next });
        for (int i = 0; i < details.Length; i++)
        {
            int index = i;
            details[i].AccessibleName = $"최근 {i + 1}번째 경기 기록";
            details[i].Click += (_, _) =>
            {
                _ = connection.Send(board.Open(profile.Recent[index]));
                LayoutScreen();
            };
        }
        previous.Click += (_, _) => { board.Previous(); LayoutScreen(); };
        next.Click += (_, _) => { board.Next(); LayoutScreen(); };
        ranking.Click += (_, _) =>
        {
            profileOpen = !profileOpen;
            notice = "";
            if (profileOpen) LoadProfile();
            LayoutScreen();
        };
        mapMenu.Click += (_, _) =>
        {
            maps.Toggle(LocalMember);
            notice = "";
            LayoutScreen();
        };
        for (int i = 0; i < choices.Length; i++)
        {
            string key = CharacterArt.Ids[i];
            var card = new Button
            {
                AccessibleName = CharacterArt.Label(key),
                AccessibleDescription = CharacterArt.Description(key),
                BackColor = Pine,
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Visible = false
            };
            card.FlatAppearance.BorderSize = 0;
            card.FlatAppearance.MouseOverBackColor = Color.FromArgb(51, 91, 75);
            card.FlatAppearance.MouseDownBackColor = Ink;
            card.Paint += (_, e) => PaintChoice(e.Graphics, card, key);
            card.Click += (_, _) => SelectCharacter(key);
            choices[i] = card;
            Controls.Add(card);
        }
        primary.Click += (_, _) => Primary();
        leave.Click += (_, _) => Disconnect("");
        leave.Text = "나가기";
        leave.AccessibleName = "나가기";
        Resize += (_, _) => LayoutScreen();
        Deactivate += (_, _) => held.Clear();
        KeyDown += (_, e) => held.Add(e.KeyCode);
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape && profileOpen)
            {
                if (board.ShowingDetail) board.Close();
                else profileOpen = false;
                LayoutScreen();
            }
            if (e.KeyCode == Keys.Escape && maps.Open && !maps.Pending)
            {
                maps.Close();
                LayoutScreen();
            }
        };
        KeyUp += (_, e) => held.Remove(e.KeyCode);
        clock.Tick += (_, _) => Frame();
        FormClosed += (_, _) =>
        {
            clock.Stop();
            connection?.Dispose();
        };
        LayoutScreen();
        clock.Start();
    }

    void DimensionField(TextBox box, string name, int max, string value)
    {
        box.AccessibleName = name;
        box.MaxLength = max;
        box.Text = value;
        box.BackColor = Cream;
        box.ForeColor = Ink;
        box.BorderStyle = BorderStyle.FixedSingle;
    }

    void SetMaps(MapInfo[] options)
    {
        maps = new LobbyMaps(options);
        foreach (var button in mapButtons) button.Dispose();
        mapButtons.Clear();
        foreach (var map in maps.Options)
        {
            var button = new Button
            {
                Text = map.Name + " 선택",
                BackColor = Gold, ForeColor = Ink, Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat, Visible = false
            };
            button.FlatAppearance.BorderSize = 0;
            button.Click += (_, _) =>
            {
                if (!maps.Open || !maps.CanChoose(LocalMember) || AwaitingReply) return;
                var request = maps.Select(map);
                LayoutScreen();
                _ = connection.Send(request);
            };
            mapButtons.Add(button);
            Controls.Add(button);
        }
    }

    Font Face(int pixels, bool bold)
    {
        var key = (Math.Max(8, pixels), bold);
        if (!fonts.TryGetValue(key, out var f))
            fonts[key] = f = new Font("Malgun Gothic", key.Item1, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        return f;
    }

    void Place(Control c, int x, int y, int w, int h)
    {
        float s = ScaleFactor;
        c.Bounds = new Rectangle((int)(OffsetX + x * s), (int)(OffsetY + y * s), (int)(w * s), (int)(h * s));
        c.Font = Face((int)(20 * s), c is Button);
    }

    void LayoutScreen()
    {
        bool connect = view == View.Connect, guest = mode == EntryMode.Guest;
        nickname.Visible = connect && mode != EntryMode.Login;
        host.Visible = connect && guest;
        loginId.Visible = password.Visible = connect && !guest;
        loginId.Enabled = password.Enabled = nickname.Enabled = host.Enabled = !connecting;
        for (int i = 0; i < modes.Length; i++)
        {
            var button = modes[i];
            button.Visible = connect;
            button.Enabled = !connecting;
            button.BackColor = i == (int)mode ? Leaf : Pine;
            button.ForeColor = i == (int)mode ? Ink : Cream;
            Place(button, 506 + i * 128, 147, 119, 44);
        }
        primary.Visible = view != View.Game;
        leave.Visible = view == View.Lobby && !profileOpen;
        ranking.Visible = view == View.Lobby && !maps.Open;
        ranking.Text = profileOpen ? "대기실로" : "랭킹 · 전적";
        ranking.BackColor = Leaf;
        Place(ranking, profileOpen ? 61 : 216, 509, 163, 52);
        for (int i = 0; i < details.Length; i++)
        {
            details[i].Visible = profileOpen && !board.ShowingDetail && i < (profile?.Recent?.Length ?? 0);
            Place(details[i], 807, 102 + 82 * i, 78, 44);
        }
        previous.Visible = next.Visible = profileOpen && board.ShowingDetail;
        previous.Enabled = board.HasPrevious;
        next.Enabled = board.HasNext;
        Place(previous, 246, 509, 110, 52);
        Place(next, 467, 509, 110, 52);
        Place(nickname, 506, guest ? 245 : 371, 375, 40);
        Place(loginId, 506, 228, 375, 40);
        Place(password, 506, 299, 375, 40);
        Place(host, 506, 339, 375, 46);
        var member = LocalMember;
        mapMenu.Visible = view == View.Lobby && !profileOpen && maps.HostId == id && maps.Current != null;
        mapMenu.Text = maps.Open ? "닫기" : "맵 선택";
        mapMenu.Enabled = maps.CanChoose(member) && !AwaitingReply;
        Place(mapMenu, 756, 20, 142, 44);
        for (int i = 0; i < mapButtons.Count; i++)
        {
            var button = mapButtons[i];
            button.Visible = view == View.Lobby && maps.Open;
            button.Enabled = mapMenu.Enabled;
            button.BackColor = maps.Options[i] == maps.Current ? Leaf : Gold;
            Place(button, 60 + 426 * (i % 2), 229 + 208 * (i / 2), 412, 48);
        }
        for (int i = 0; i < choices.Length; i++)
        {
            var choice = choices[i];
            choice.Visible = view == View.Lobby && !maps.Open && !profileOpen;
            if (view != View.Lobby || maps.Open || profileOpen) continue;
            Place(choice, 60 + i * 212, 83, 202, 160);
            choice.Enabled = member != null && !member.Ready && !AwaitingReply;
            choice.Invalidate();
        }
        if (view == View.Connect)
        {
            Place(primary, 506, 422, 375, 57);
            primary.Text = connecting ? "연결 중…" : guest ? "입장하기" :
                mode == EntryMode.Register ? "가입 후 입장" : "로그인 후 입장";
            primary.Enabled = !connecting;
        }
        else if (view == View.Lobby)
        {
            Place(primary, 556, 509, 340, 52);
            Place(leave, 61, 509, 140, 52);
            primary.Text = profileOpen ? "새로고침" : member?.Ready == true ? "준비 취소" : "준비하기";
            if (profileOpen && board.ShowingDetail)
            {
                Place(primary, 608, 509, 288, 52);
                primary.Text = "목록으로";
            }
            primary.Enabled = profileOpen ? profile != null : member != null && !AwaitingReply && !maps.Open;
        }
        else if (view == View.Result)
        {
            Place(primary, 556, 509, 340, 52);
            primary.Text = "대기실로";
            primary.Enabled = true;
        }

        primary.AccessibleName = primary.Text;
        AcceptButton = view == View.Game ? null : primary;
        if (view == View.Game)
            ActiveControl = null;
        Invalidate();
    }

    void Primary()
    {
        if (view == View.Connect && !connecting)
        {
            if ((mode != EntryMode.Login && string.IsNullOrWhiteSpace(nickname.Text)) ||
                (mode == EntryMode.Guest && string.IsNullOrWhiteSpace(host.Text)))
            {
                notice = "닉네임과 접속 정보를 확인하세요.";
                Invalidate();
                return;
            }

            connection?.Dispose();
            connection = new ArenaConnection();
            connecting = true;
            notice = "서버에 연결 중…";
            LayoutScreen();
            _ = connection.Join(host.Text.Trim(), tcpPort, udpPort, nickname.Text.Trim(), mode, loginId.Text, password.Text);
            password.Clear();
        }
        else if (view == View.Lobby && profileOpen)
        {
            if (board.ShowingDetail) board.Close();
            else LoadProfile();
            LayoutScreen();
        }
        else if (view == View.Lobby && !maps.Open && !AwaitingReply && LocalMember is { } member)
        {
            pendingReady = !member.Ready;
            notice = "";
            LayoutScreen();
            _ = connection.Send(new Packet { Type = "ready", Ready = pendingReady.Value });
        }
        else if (view == View.Result)
        {
            view = View.Lobby;
            notice = "";
            LayoutScreen();
        }
    }

    void LoadProfile()
    {
        board.Close();
        profile = null;
        board.Refresh(connection, Now, true);
    }

    void SelectCharacter(string key)
    {
        var member = LocalMember;
        if (view != View.Lobby || maps.Open || member == null || member.Ready || AwaitingReply || member.Character == key)
            return;
        pendingCharacter = key;
        notice = "";
        LayoutScreen();
        _ = connection.Send(new Packet { Type = "select", Character = key });
    }

    void Disconnect(string reason)
    {
        profileOpen = false;
        profile = null;
        connection?.Dispose();
        connection = null;
        connecting = false;
        pendingReady = null;
        pendingCharacter = null;
        maps.Close();
        room = Array.Empty<Player>();
        id = 0;
        view = View.Connect;
        notice = reason;
        Text = "Animal Fighter";
        held.Clear();
        feedback.Reset();
        collected.Clear();
        showResultAt = 0;
        LayoutScreen();
    }

    void Frame()
    {
        if (connection == null)
            return;
        while (connection != null && connection.TryRead(out var json))
            ApplyMessage(Packet.Read(json));
        if (connection == null)
            return;
        string error = connection.TakeFailure();
        if (error != null)
        {
            Disconnect(error);
            return;
        }

        string snapshot = connection.TakeSnapshot();
        if (view == View.Lobby && profileOpen && profile != null) board.Refresh(connection, Now);
        if (view == View.Result && (Now - resultStarted < .65 || feedback.Notices.Count > 0))
        {
            feedback.Prune(Now);
            Invalidate();
        }
        if (view != View.Game)
            return;
        double seconds = Now;
        feedback.Prune(seconds);
        while (collected.Count > 0 && seconds - collected[0].Time >= .75)
            collected.RemoveAt(0);
        if (showResultAt > 0)
        {
            if (seconds >= showResultAt)
            {
                showResultAt = 0;
                resultStarted = seconds;
                view = View.Result;
                LayoutScreen();
            }
            else Invalidate();
            return;
        }
        if (snapshot != null)
        {
            var state = Packet.Read(snapshot);
            if (state.Type == "state" && state.MatchId == matchId && state.Tick > tick)
            {
                tick = state.Tick;
                remaining = state.Remaining;
                sudden = state.Sudden;
                feedback.SetSudden(sudden, seconds);
                safeRadius = state.SafeRadius;
                train = state.Train;
                ice = state.Ice;
                fighters = state.Players ?? Array.Empty<Player>();
                bullets = state.Bullets ?? Array.Empty<Bullet>();
                items = state.Items ?? Array.Empty<Pickup>();
            }
        }

        long now = elapsed.ElapsedMilliseconds;
        float f = 1f - MathF.Exp(-.025f * Math.Max(0, now - previousFrame));
        previousFrame = now;
        foreach (var p in fighters)
        {
            var current = new PointF(p.X, p.Y);
            if (positions.TryGetValue(p.Id, out var old))
                current = new PointF(old.X + (p.X - old.X) * f, old.Y + (p.Y - old.Y) * f);
            positions[p.Id] = current;
        }

        if (feedback.Countdown == 0 && now >= nextSend)
        {
            nextSend = now + 33;
            int Axis(Keys a, Keys b) => held.Contains(a) || held.Contains(b) ? 1 : 0;
            connection.SendInput(new Packet { Type = "input", Id = id, Token = token, MatchId = matchId, Seq = ++sequence, Dx = Axis(Keys.D, Keys.Right) - Axis(Keys.A, Keys.Left), Dy = Axis(Keys.W, Keys.Up) - Axis(Keys.S, Keys.Down), Fire = held.Contains(Keys.Space) });
        }

        Invalidate();
    }

    void ApplyMessage(Packet p)
    {
        switch (p.Type)
        {
            case "welcome":
                id = p.Id;
                if (!string.IsNullOrEmpty(p.Name)) nickname.Text = p.Name;
                token = p.Token;
                SetMaps(p.Maps);
                connecting = false;
                view = View.Lobby;
                notice = "";
                Text = "Animal Fighter · " + nickname.Text;
                break;
            case "profile":
                if (profileOpen) profile = p;
                break;
            case "timeline":
                board.Receive(p);
                break;
            case "room":
                room = p.Players ?? Array.Empty<Player>();
                maps.Sync(p, id);
                required = p.Required;
                capacity = Math.Max(required, p.Capacity);
                if (LocalMember?.Character == pendingCharacter) pendingCharacter = null;
                if (LocalMember?.Ready == pendingReady) pendingReady = null;
                break;
            case "cancelStart":
                if (view != View.Game || p.MatchId != matchId || feedback.Countdown == 0) return;
                view = View.Lobby;
                notice = p.Message;
                feedback.Reset();
                held.Clear();
                break;
            case "countdown":
            case "start":
                if (view != View.Game || p.MatchId != matchId) held.Clear();
                profileOpen = false;
                maps.Close();
                pendingReady = null;
                pendingCharacter = null;
                matchId = p.MatchId;
                mapId = p.MapId;
                train = null;
                ice = p.Ice;
                view = View.Game;
                remaining = 120;
                tick = -1;
                sequence = 0;
                safeRadius = -1;
                sudden = false;
                lastHitTick = -1;
                lastPickupTick = -1;
                collected.Clear();
                showResultAt = 0;
                feedback.Reset(p.Countdown, Now);
                fighters = p.Players ?? Array.Empty<Player>();
                obstacles = p.Obstacles ?? Array.Empty<Obstacle>();
                items = p.Items ?? Array.Empty<Pickup>();
                bullets = Array.Empty<Bullet>();
                positions.Clear();
                previousFrame = elapsed.ElapsedMilliseconds;
                nextSend = 0;
                break;
            case "pickup":
                if (view != View.Game || showResultAt > 0 || p.MatchId != matchId ||
                    p.Tick <= lastPickupTick || p.Pickups == null) return;
                lastPickupTick = p.Tick;
                foreach (var pickup in p.Pickups)
                    collected.Add((pickup, Now));
                Invalidate();
                return;
            case "hit":
                if (view == View.Game && showResultAt == 0 && p.MatchId == matchId && p.Tick > lastHitTick && p.Hits != null)
                {
                    lastHitTick = p.Tick;
                    double received = Now;
                    bool scored = feedback.Record(p, fighters, id, received);
                    if (ContainsFocus && (scored || p.Hits.Length > 0))
                        PlayImpactSound(scored);
                    Invalidate();
                }
                return;
            case "end":
                if (view != View.Game || showResultAt > 0 || p.MatchId != matchId)
                    return;
                scores = p.Results ?? Array.Empty<Score>();
                ice = p.Ice;
                safeRadius = p.SafeRadius;
                remaining = p.Remaining;
                outcome = p.Outcome;
                held.Clear();
                double ended = Now;
                showResultAt = feedback.ShowUntil > ended ? feedback.ShowUntil : 0;
                if (showResultAt == 0)
                {
                    resultStarted = ended;
                    view = View.Result;
                }
                else
                {
                    bullets = Array.Empty<Bullet>();
                    foreach (var fighter in fighters)
                    {
                        var score = Array.Find(scores, s => s.Id == fighter.Id);
                        if (score == null) continue;
                        fighter.Hp = score.Hp;
                        fighter.Alive = score.Hp > 0;
                    }
                }
                break;
            case "error":
                if (id == 0)
                {
                    Disconnect(p.Message);
                    return;
                }

                pendingReady = null;
                pendingCharacter = null;
                maps.Close();
                notice = p.Message;
                break;
        }

        LayoutScreen();
    }

    void PlayImpactSound(bool scored)
    {
        try { (scored ? knockoutSound : hitSound)?.Play(); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
        {
            // 오디오 출력에 실패해도 경기와 화면 갱신은 계속한다.
            Debug.WriteLine(ex.Message);
        }
    }

    static Bitmap CreatePortrait(string key, bool flash)
    {
        var rows = CharacterArt.Rows(key);
        var image = new Bitmap(rows[0].Length, rows.Length);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                char pixel = rows[y][x];
                if (pixel == '.') continue;
                Color c = TileColor(CharacterArt.Color(pixel));
                if (flash)
                    c = Color.FromArgb((c.R + 765) / 4, (c.G + 735) / 4, (c.B + 576) / 4);
                image.SetPixel(x, y, c);
            }

        return image;
    }

    Bitmap Portrait(string key, bool flash = false)
    {
        var sprites = flash ? flashes : portraits;
        return key != null && sprites.TryGetValue(key, out var image) ? image : sprites["fox"];
    }

    void DrawAvatar(Graphics g, RectangleF area, string character, int slot, bool flash = false)
    {
        Sprite(g, Portrait(character, flash), area);
        if (slot >= 1 && slot <= scarves.Length)
            Sprite(g, scarves[slot - 1], area);
    }

    void DrawNumber(Graphics g, int slot, float x, float y, int size)
    {
        Fill(g, new RectangleF(x, y, size, size), PlayerColor(slot));
        Caption(g, slot.ToString(), x - 2, y - 1, size + 4, size + 1, size <= 19 ? 14 : 16, Ink, true, true);
    }

    static Color TileColor(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));

    static Bitmap PixelImage(int[,] pixels)
    {
        var image = new Bitmap(pixels.GetLength(0), pixels.GetLength(1));
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
        {
            int color = pixels[x, y];
            if (color != 0) image.SetPixel(x, y, TileColor(color));
        }
        return image;
    }

    static Bitmap CreateTile(string[] pixels)
    {
        var image = new Bitmap(pixels[0].Length, pixels.Length);
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
        {
            char code = pixels[y][x];
            if (code != '.')
                image.SetPixel(x, y, TileColor(ArenaTiles.Color(code)));
        }
        return image;
    }

    static Bitmap CreateTerrain()
    {
        var bitmap = new Bitmap(320, 192);
        var rng = new Random(132);
        using var g = Graphics.FromImage(bitmap);
        for (int y = 0; y < 192; y += 8)
            for (int x = 0; x < 320; x += 8)
            {
                int shade = (int)(3 * Math.Sin(x * .07) + 3 * Math.Cos(y * .13));
                Fill(g, new RectangleF(x, y, 8, 8), Color.FromArgb(96 + shade, 133 + shade, 88 + shade));
            }

        using (var trail = new Pen(Color.FromArgb(152, 151, 100), 24))
            g.DrawBezier(trail, -20, 90, 80, 175, 240, 12, 345, 111);
        for (int i = 0; i < 1650; i++)
        {
            int x = rng.Next(320), y = rng.Next(192);
            Fill(g, new RectangleF(x, y, 2, 1), i % 17 == 0 ? Cream : Color.FromArgb(75, 106, 71));
            if (i % 17 == 0)
                Fill(g, new RectangleF(x + 1, y + 1, 1, 2), Color.FromArgb(179, 190, 122));
        }

        return bitmap;
    }

    static void Fill(Graphics g, RectangleF rect, Color color)
    {
        using var brush = new SolidBrush(color);
        g.FillRectangle(brush, rect);
    }

    void Caption(Graphics g, string text, float x, float y, float w, float h, int px, Color color, bool bold = false, bool centered = false)
    {
        using var brush = new SolidBrush(color);
        g.DrawString(text ?? "", Face(px, bold), brush, new RectangleF(x, y, w, h), centered ? center : left);
    }

    void Sprite(Graphics g, Bitmap tex, RectangleF rect)
    {
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(tex, rect);
        g.PixelOffsetMode = PixelOffsetMode.Default;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        float s = ScaleFactor;
        g.TranslateTransform(OffsetX, OffsetY);
        g.ScaleTransform(s, s);
        if (view == View.Game)
        {
            DrawGame(g);
            return;
        }
        if (view == View.Lobby)
        {
            DrawLobby(g);
            return;
        }

        if (view == View.Result)
        {
            RoundUI(g).Results(scores, id, outcome, feedback, Now, resultStarted);
            return;
        }
        Caption(g, "ANIMAL FIGHTER", 54, 26, 800, 66, 46, Cream, true);
        Caption(g, "애니멀 파이터   /   온라인 배틀로얄", 57, 91, 800, 38, 20, Fog);
        DrawConnect(g);
        Caption(g, "WASD / 방향키    이동·조준           SPACE    기본 공격", 57, 579, 824, 48, 16, Fog);
    }

    void DrawConnect(Graphics g)
    {
        Sprite(g, terrain, new RectangleF(57, 151, 405, 385));
        Sprite(g, Portrait("fox"), new RectangleF(146, 211, 227, 227));
        Fill(g, new RectangleF(92, 460, 336, 3), Cream);
        Caption(g, "마지막까지 살아남으세요", 65, 469, 389, 50, 23, Cream, true, true);
        if (mode == EntryMode.Guest)
        {
            Caption(g, "닉네임", 506, 208, 370, 32, 16, Fog);
            Caption(g, "서버 주소", 506, 300, 370, 32, 16, Fog);
        }
        else
        {
            Caption(g, "아이디   영문·숫자·밑줄 3~24자", 506, 194, 375, 32, 16, Fog);
            Caption(g, "비밀번호   8~64자", 506, 265, 375, 32, 16, Fog);
            if (mode == EntryMode.Register) Caption(g, "닉네임", 506, 337, 375, 32, 16, Fog);
        }
        string hint = mode == EntryMode.Guest ? "게스트 전적은 닉네임별로 기록됩니다." : "같은 PC의 서버에 접속합니다.  127.0.0.1";
        Caption(g, notice.Length > 0 ? notice : hint, 505, 480, 405, 68, 15, notice.Length > 0 ? Gold : Fog);
    }

    void PaintChoice(Graphics g, Button card, string key)
    {
        bool selected = LocalMember?.Character == key;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.ScaleTransform(card.Width / 202f, card.Height / 160f);
        if (selected)
        {
            Fill(g, new RectangleF(0, 0, 202, 160), Gold);
            Fill(g, new RectangleF(4, 4, 194, 152), Color.FromArgb(70, 75, 49));
            using var check = new Pen(Gold, 4);
            g.DrawLines(check, new Point[] { new(164, 22), new(171, 29), new(185, 15) });
        }
        else if (card.Focused)
        {
            using var focus = new Pen(Fog, 2);
            g.DrawRectangle(focus, 2, 2, 198, 156);
        }
        DrawAvatar(g, new RectangleF(61, 8, 80, 80), key, LocalMember?.Slot ?? 0);
        Caption(g, CharacterArt.Label(key), 5, 88, 192, 32, 23, selected ? Gold : Cream, true, true);
        Caption(g, CharacterArt.Brief(key), 3, 121, 196, 30, 16, selected ? Cream : Fog, false, true);
    }

    void DrawProfile(Graphics g)
    {
        board.Draw(profile, maps.Options,
            (value, x, y, w, h, size, tone, bold) => Caption(g, value, x, y, w, h, size, tone switch
            {
                LobbyProfile.Tone.Gold => Gold, LobbyProfile.Tone.Green => Leaf,
                LobbyProfile.Tone.Subtle => Fog, _ => Cream
            }, bold),
            (x, y, w, h, dark) => Fill(g, new RectangleF(x, y, w, h), dark ? Ink : Pine));
    }

    void DrawLobby(Graphics g)
    {
        if (profileOpen)
        {
            DrawProfile(g);
            return;
        }
        Caption(g, maps.Open ? "맵 선택" : "캐릭터 선택", 56, 11, 212, 62, 35, Cream, true);
        Caption(g, $"대기실   {room.Length} / {capacity}명", 270, 18, 175, 50, 20, Fog, true);
        if (maps.Current != null)
        {
            float right = maps.HostId == id ? 734 : 898;
            Caption(g, "현재 맵", right - 235, 18, 70, 50, 16, Fog, true, true);
            Caption(g, maps.Current.Name, right - 165, 18, 117, 50, 21, Cream, true, true);
            if (maps.Confirmed)
                Caption(g, "확정", right - 48, 18, 48, 50, 16, Leaf, true, true);
        }
        if (maps.Open)
        {
            for (int i = 0; i < maps.Options.Length; i++)
            {
                var map = maps.Options[i];
                float x = 60 + 426 * (i % 2), y = 83 + 208 * (i / 2);
                Fill(g, new RectangleF(x, y, 412, 146), Pine);
                var preview = new RectangleF(x + 12, y + 10, 210, 126);
                DrawField(g, preview, map.Obstacles, map.Id, IceArt.Preview);
                if (map.Id == RailwayArt.MapId) DrawTrain(g, preview, RailwayArt.Preview);
                if (map.Id == FieldArt.Storm) DrawStorm(g, preview, 4);
                var info = map.Description;
                Caption(g, map.Name, x + 235, y + 8, 174, 37, 23, Cream, true);
                Caption(g, info.Rule, x + 235, y + 51, 174, 26, 16, Fog);
                Caption(g, info.Danger, x + 235, y + 78, 174, 26, 16, map.Id == "plain" ? Fog : Gold);
                Caption(g, info.Detail, x + 235, y + 105, 174, 26, 16, Fog);
            }
        }
        else
        {
            string selected = LocalMember?.Character ?? "fox";
            Fill(g, new RectangleF(60, 254, 838, 48), Ink);
            Caption(g, CharacterArt.Label(selected), 73, 254, 82, 48, 19, Gold, true, true);
            Caption(g, CharacterArt.Description(selected), 170, 254, 718, 48, 18, Cream);
        }
        for (int i = 0; !maps.Open && i < capacity; i++)
        {
            float y = 317 + i * 44;
            if (i >= room.Length)
            {
                Fill(g, new RectangleF(61, y, 835, 39), Color.FromArgb(30, 59, 51));
                Caption(g, "입장 대기", 125, y, 680, 39, 16, Fog);
                continue;
            }

            var p = room[i];
            Fill(g, new RectangleF(61, y, 835, 39), Pine);
            DrawNumber(g, p.Slot, 72, y + 7, 25);
            DrawAvatar(g, new RectangleF(108, y + 2, 35, 35), p.Character, p.Slot);
            Caption(g, p.Name + (p.Id == id ? "  (나)" : ""), 155, y, 330, 39, 19, p.Id == id ? Gold : Cream, true);
            if (p.Id == maps.HostId)
                Caption(g, "방장", 490, y, 74, 39, 17, Gold, true, true);
            Caption(g, CharacterArt.Label(p.Character), 586, y, 118, 39, 17, PlayerColor(p.Slot), true, true);
            Caption(g, p.Ready ? "준비 완료" : "준비 중", 735, y, 142, 39, 17, p.Ready ? Leaf : Fog, true, true);
        }

        string hint = LocalMember?.Ready == true ? "준비 중에는 변경 불가" : "";
        Caption(g, notice.Length > 0 ? notice : hint, 382, 507, 170, 56, 14, notice.Length > 0 ? Gold : Fog, false, true);
        string rules = maps.Open ? "맵을 바꾸면 참가자 전원이 다시 준비해야 합니다." :
            maps.Current?.Hint ?? $"{required}명 이상 입장하고 전원이 준비하면 시작합니다.";
        Caption(g, rules, 57, 574, 842, 40, 17, Fog);
    }

    static PointF Point(float x, float y) => Point(Field, x, y);
    static PointF Point(RectangleF field, float x, float y) => new(field.X + (x + 10) * field.Width / 20, field.Y + (6 - y) * field.Height / 12);

    void DrawField(Graphics g, RectangleF field, Obstacle[] boxes, string fieldId, IceView floor)
    {
        if (fieldId == IceArt.MapId && floor != null)
        {
            Sprite(g, water, field);
            float width = field.Width / 5, height = field.Height / 3;
            bool flash = floor != IceArt.Preview && (int)(Now * 5) % 2 == 0;
            for (int i = 0; i < 15; i++)
            {
                if (floor.IsWater(i)) continue;
                var tile = new RectangleF(field.X + i % 5 * width, field.Y + i / 5 * height, width, height);
                Sprite(g, tiles[floor.Tile(i, flash)], tile);
            }
            return;
        }
        Sprite(g, fieldId == RailwayArt.MapId ? yard : fieldId == FieldArt.Storm ? grassland : terrain, field);
        foreach (var obstacle in boxes)
        {
            var middle = Point(field, obstacle.X, obstacle.Y);
            float size = obstacle.Size * field.Width / 20;
            var bounds = new RectangleF(middle.X - size / 2, middle.Y - size / 2, size, size);
            Fill(g, new RectangleF(bounds.X + 3, bounds.Y + 5, size, size), Color.FromArgb(100, Ink));
            Sprite(g, crate, bounds);
        }
    }

    void DrawTrain(Graphics g, RectangleF field, TrainView pass)
    {
        float unit = field.Width / 20, center = field.Y + field.Height / 2;
        if (pass.Warning > 0)
        {
            var path = new RectangleF(field.X, center - 1.25f * unit, field.Width, 2.5f * unit);
            Fill(g, path, Color.FromArgb(154 + (int)(36 * Math.Sin(Now * 12)), 242, 33, 23));
            Sprite(g, warningLane, path);
            return;
        }
        var state = g.Save();
        g.SetClip(field, CombineMode.Intersect);
        float height = pass.HalfHeight * 2 * unit;
        foreach (var car in RailwayArt.Cars(pass))
            Sprite(g, cars[car.Kind], new RectangleF(field.X + (car.Left + 10) * unit, center - height / 2, car.Width * unit, height));
        g.Restore(state);
    }

    void DrawStorm(Graphics g, RectangleF area, float radius)
    {
        if (storm.Update(radius))
        {
            var bounds = new Rectangle(0, 0, stormImage.Width, stormImage.Height);
            var data = stormImage.LockBits(bounds, ImageLockMode.WriteOnly, stormImage.PixelFormat);
            try { Marshal.Copy(storm.Pixels, 0, data.Scan0, storm.Pixels.Length); }
            finally { stormImage.UnlockBits(data); }
        }
        Sprite(g, stormImage, area);
    }

    void DrawGame(Graphics g)
    {
        double now = Now;
        var ui = RoundUI(g);
        bool finalSeconds = sudden && remaining <= 10;
        float pulse = sudden ? feedback.Pulse(now, remaining) : 0;
        Color clockColor = finalSeconds ? Ember : sudden ? Gold : Cream;
        string title = mapId == "plain" ? "애니멀 파이터" : maps.Current?.Name;
        Caption(g, sudden ? "서든데스" : title, 58, 12, 315, 59, 30, sudden ? Gold : Cream, true);
        Caption(g, $"{remaining / 60:00}:{remaining % 60:00}", 733, 9, 166, 58, finalSeconds ? 43 : 38, clockColor, true, true);
        if (finalSeconds)
        {
            for (int i = 0; i < 10; i++)
                Fill(g, new RectangleF(751 + 13 * i, 65, 10, 3), i < remaining ? Ember : Pine);
        }
        Fill(g, new RectangleF(Field.X - 3, Field.Y - 3, Field.Width + 6, Field.Height + 6), Ink);
        var player = Array.Find(fighters, p => p.Id == id);
        DrawField(g, Field, obstacles, mapId, ice);
        if (mapId == IceArt.MapId && ice != null)
        {
            Fill(g, new RectangleF(320, 17, 320, 46), ice.Warning > 0 ? Color.FromArgb(185, 51, 31) : Color.FromArgb(32, 87, 118));
            Caption(g, ice.Label(remaining), 320, 17, 320, 46, 20, Color.White, true, true);
        }
        if (mapId == RailwayArt.MapId && train?.Visible == true)
        {
            DrawTrain(g, Field, train);
            bool warning = train.Warning > 0;
            Fill(g, new RectangleF(354, 17, 252, 46), warning ? Color.FromArgb(177, 41, 31) : Pine);
            Caption(g, warning ? $"열차 진입 {train.Warning}초 전" : "열차 통과 중", 354, 17, 252, 46, 22, warning ? Color.White : Gold, true, true);
        }
        if (mapId == FieldArt.Storm && safeRadius >= 0)
        {
            DrawStorm(g, Field, safeRadius);
            bool outside = FieldArt.Outside(player, safeRadius);
            Fill(g, new RectangleF(310, 17, 340, 46), outside ? Color.FromArgb(156, 57, 88) : Color.FromArgb(78, 58, 118));
            Caption(g, FieldArt.StormLabel(safeRadius, remaining, outside), 310, 17, 340, 46, 20, Color.White, true, true);
        }

        ui.DrawNotices(feedback, now);
        foreach (var item in items)
        {
            if (!itemIcons.TryGetValue(item.Kind, out var icon)) continue;
            var point = Point(item.X, item.Y);
            float bob = 2 * MathF.Sin((float)now * 4 + item.Id);
            Fill(g, new RectangleF(point.X - 13, point.Y + 12, 26, 5), Color.FromArgb(110, Ink));
            Sprite(g, icon, new RectangleF(point.X - 17, point.Y - 19 + bob, 34, 34));
        }

        tags.Clear();
        foreach (var p in fighters)
            if (p.Alive && p.Id != id) DrawFighter(p);
        if (player?.Alive == true) DrawFighter(player);
        DrawTags(g);

        void DrawFighter(Player p)
        {
            PointF pos = positions.TryGetValue(p.Id, out var smooth) ? smooth : new PointF(p.X, p.Y);
            var o = Point(pos.X, pos.Y);
            Fill(g, new RectangleF(o.X - 16, o.Y + 13, 32, 5), Pine);
            if (p.Guarded)
            {
                using var shield = new Pen(Color.FromArgb(160, 247, 255), 3);
                g.DrawEllipse(shield, o.X - 23, o.Y - 26, 46, 46);
            }
            bool struck = feedback.Impacts.Any(h => h.Id == p.Id && h.Age(now) < .11f);
            DrawAvatar(g, new RectangleF(o.X - 21, o.Y - 24, 42, 42), p.Character, p.Slot, struck);
            var dir = new System.Numerics.Vector2(p.Dx, p.Dy);
            if (dir.LengthSquared() > 0)
                dir = System.Numerics.Vector2.Normalize(dir);
            Fill(g, new RectangleF(o.X + 21 * dir.X - 2, o.Y - 21 * dir.Y - 2, 5, 5), p.Id == id ? Gold : Cream);
            if (showResultAt == 0) ui.Flash(p, o.X, o.Y, tick);
            Fill(g, new RectangleF(o.X - 20, o.Y - 33, 40, 6), Ink);
            Fill(g, new RectangleF(o.X - 19, o.Y - 32, 38 * Math.Clamp(p.Hp / 100f, 0, 1), 4), PlayerColor(p.Slot));
            tags.Add(p, p.Id == id, o.X, o.Y, g.MeasureString(p.Name, Face(14, true)).Width);
        }

        foreach (var b in bullets)
        {
            var o = Point(b.X, b.Y);
            float radius = b.Radius > 0 ? b.Radius * Field.Width / 20 : 7.5f;
            Fill(g, new RectangleF(o.X - radius, o.Y - radius, radius * 2, radius * 2), Ink);
            float core = radius * .6f;
            Fill(g, new RectangleF(o.X - core, o.Y - core, core * 2, core * 2), radius > 9 ? Ember : Gold);
            Fill(g, new RectangleF(o.X - core + 1, o.Y - core + 1, core * .7f, core * .7f), Cream);
        }

        if (sudden)
        {
            using var rim = new Pen(Color.FromArgb((int)(125 + pulse * 90), finalSeconds ? Ember : Gold), finalSeconds ? 4 : 3);
            g.DrawRectangle(rim, Field.X - 1, Field.Y - 1, Field.Width + 2, Field.Height + 2);
            DrawSuddenIntro(g, feedback.Intro(now));
        }
        float ownHit = 0;
        foreach (var notice in feedback.Notices)
        {
            var at = Point(notice.Event.X, notice.Event.Y);
            ui.Burst(notice, now, at.X, at.Y);
        }
        foreach (var hit in feedback.Impacts)
        {
            float age = hit.Age(now);
            if (hit.Id == id) ownHit = Math.Max(ownHit, 1 - age / .24f);
            var at = Point(hit.X, hit.Y);
            DrawImpact(g, at, age, hit.Damage, hit.Knockout, hit.Id == id);
            if (hit.MyHit) ui.HitMarker(at.X, at.Y, age, hit.Knockout);
        }
        if (ownHit > 0) DrawHitCorners(g, ownHit);
        foreach (var entry in collected)
            DrawPickup(g, entry.Event, (float)(now - entry.Time));

        int hp = player?.Hp ?? 0;
        if (hp > 0) DrawBuffs(g, player);
        string status = showResultAt > 0 ? "경기 종료" : hp > 0 ? "내 체력   " + hp : "탈락 · 관전 중";
        Caption(g, status, 60, 589, 188, 48, 20, ownHit > 0 ? Ember : hp > 0 ? Cream : Gold, true);
        Caption(g, $"생존  {tags.Count}/{fighters.Length}", 800, 590, 106, 44, 17, Fog, true, true);
        ui.Hud(feedback, player?.Kills ?? 0, now);
    }

    void DrawTags(Graphics g)
    {
        tags.Arrange(Field.Left + 2, Field.Top + 2, Field.Right - 2, Field.Bottom - 2);
        for (int i = 0; i < tags.Count; i++)
        {
            var tag = tags[i];
            if (tag.Mine)
                Sprite(g, arrow, new RectangleF(tag.X - 12, tag.Y - 50, 24, 14));
            Fill(g, new RectangleF(tag.Left, tag.Top, tag.Width, PlayerTags.Height), Ink);
            DrawNumber(g, tag.Player.Slot, tag.Left + 1, tag.Top + 1, 19);
            Caption(g, tag.Player.Name, tag.Left + 23, tag.Top - 1, tag.Width - 25, 22, 14, tag.Mine ? Gold : Cream, true);
        }
    }

    void DrawPickup(Graphics g, PickupEvent pickup, float age)
    {
        var at = Point(pickup.X, pickup.Y);
        float x = Math.Clamp(at.X - 51, Field.Left + 5, Field.Right - 107);
        float y = at.Y + 52 - 18 * age;
        if (at.Y + 80 > Field.Bottom)
            y = at.Y - 78 - 18 * age;
        int alpha = (int)(255 * Math.Clamp((.75f - age) / .23f, 0, 1));
        var tint = TileColor(ArenaTiles.Accent(pickup.Kind));
        string label = pickup.Kind == "heal" ? $"+{pickup.Amount} HP" : ArenaTiles.Label(pickup.Kind);
        Fill(g, new RectangleF(x, y, 102, 28), Color.FromArgb(alpha * 9 / 10, Ink));
        Caption(g, label, x, y, 102, 28, 17, Color.FromArgb(alpha, tint), true, true);
    }

    void DrawBuffs(Graphics g, Player player)
    {
        int count = (player.SpeedTicks > 0 ? 1 : 0) + (player.RapidTicks > 0 ? 1 : 0) + (player.LargeTicks > 0 ? 1 : 0);
        float x = 480 - count * 74;
        DrawBuff("speed", player.SpeedTicks);
        DrawBuff("rapid", player.RapidTicks);
        DrawBuff("large", player.LargeTicks);

        void DrawBuff(string kind, int ticks)
        {
            if (ticks <= 0) return;
            var tint = TileColor(ArenaTiles.Accent(kind));
            Sprite(g, itemIcons[kind], new RectangleF(x + 3, 599, 26, 26));
            Caption(g, ArenaTiles.Label(kind), x + 34, 592, 57, 36, 16, tint, true);
            string time = $"{Math.Ceiling(ticks / 3d) / 10:0.0}초";
            Caption(g, time, x + 88, 592, 58, 36, 16, Cream, true);
            Fill(g, new RectangleF(x + 34, 627, 97, 3), Pine);
            Fill(g, new RectangleF(x + 34, 627, 97 * Math.Clamp(ticks / Player.BuffDurationTicks, 0, 1), 3), tint);
            x += 148;
        }
    }

    void DrawSuddenIntro(Graphics g, float opacity)
    {
        if (opacity <= 0) return;
        int a = Math.Clamp((int)(opacity * 255), 0, 255);
        Point[] stripe = { new(324, 94), new(651, 94), new(636, 143), new(309, 143) };
        using var shadow = new SolidBrush(Color.FromArgb(a * 9 / 10, Ink));
        g.FillPolygon(shadow, stripe);
        using var line = new Pen(Color.FromArgb(a, Gold), 3);
        g.DrawLine(line, stripe[0], stripe[1]);
        g.DrawLine(line, stripe[2], stripe[3]);
        Caption(g, "서든데스", 327, 94, 140, 49, 25, Color.FromArgb(a, Gold), true, true);
        Caption(g, "연사·탄속 증가", 468, 94, 157, 49, 17, Color.FromArgb(a, Cream), true, true);
    }

    void DrawImpact(Graphics g, PointF at, float age, int damage, bool knockout, bool own)
    {
        const float numberTime = .55f;
        if (age < 0 || age >= numberTime) return;
        if (age < .24f)
        {
            float radius = 17 + age * (knockout ? 139 : 94);
            float size = age < .10f ? 6 : 4;
            Color sparks = Color.FromArgb((int)(255 * (1 - age / .24f)), Gold);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * (MathF.PI / 4) + .2f;
                float x = MathF.Round(at.X + MathF.Cos(angle) * radius);
                float y = MathF.Round(at.Y + MathF.Sin(angle) * radius);
                Fill(g, new RectangleF(x, y, size, size), sparks);
            }
        }
        int a = (int)(255 * Math.Clamp((numberTime - age) / .20f, 0, 1));
        float offset = own ? (at.X > Field.Right - 75 ? -39 : 39) : 0;
        float left = Math.Clamp(at.X + offset - 39, Field.Left, Field.Right - 78);
        float top = Math.Clamp(at.Y - 61 - 42 * age, Field.Top, Field.Bottom - 32);
        string amount = "-" + damage;
        Caption(g, amount, left + 2, top + 2, 78, 32, 22, Color.FromArgb(a, Ink), true, true);
        Caption(g, amount, left, top, 78, 32, 22, Color.FromArgb(a, own ? Color.LightSalmon : Cream), true, true);
    }

    static void DrawHitCorners(Graphics g, float strength)
    {
        float arm = 12 + strength * 23;
        Color color = Color.FromArgb((int)(strength * 240), Ember);
        foreach (float x in new[] { Field.Left, Field.Right })
        foreach (float y in new[] { Field.Top, Field.Bottom })
        {
            Fill(g, new RectangleF(x == Field.Left ? x : x - arm, y == Field.Top ? y : y - 5, arm, 5), color);
            Fill(g, new RectangleF(x == Field.Left ? x : x - 5, y == Field.Top ? y : y - arm, 5, arm), color);
        }
    }

    static Color Tint(int rgb, float opacity) =>
        Color.FromArgb(Math.Clamp((int)(opacity * 255), 0, 255), TileColor(rgb));

    RoundDisplay RoundUI(Graphics g) => new(
        (x, y, w, h, rgb, alpha) => Fill(g, new RectangleF(x, y, w, h), Tint(rgb, alpha)),
        (value, x, y, w, h, size, rgb, bold, centered, alpha) =>
            Caption(g, value, x, y, w, h, size, Tint(rgb, alpha), bold, centered),
        (s, x, y, size) => DrawAvatar(g, new RectangleF(x, y, size, size), s.Character, s.Slot));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            clock.Dispose();
            connection?.Dispose();
            terrain.Dispose();
            yard.Dispose();
            grassland.Dispose();
            water.Dispose();
            foreach (var tile in tiles) tile.Dispose();
            stormImage.Dispose();
            warningLane.Dispose();
            foreach (var car in cars) car.Dispose();
            crate.Dispose();
            arrow.Dispose();
            foreach (var scarf in scarves)
                scarf.Dispose();
            foreach (var icon in itemIcons.Values)
                icon.Dispose();
            foreach (var face in portraits.Values)
                face.Dispose();
            foreach (var flash in flashes.Values)
                flash.Dispose();
            hitSound?.Dispose();
            hitAudio?.Dispose();
            knockoutSound?.Dispose();
            knockoutAudio?.Dispose();
            foreach (var face in fonts.Values)
                face.Dispose();
            left.Dispose();
            center.Dispose();
        }

        base.Dispose(disposing);
    }
}
