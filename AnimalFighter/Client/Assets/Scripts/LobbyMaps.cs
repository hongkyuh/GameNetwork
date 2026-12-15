using System;

namespace AnimalFighter.Client
{
    // 두 클라이언트 모두 서버가 보낸 대기실 상태로만 선택을 확정한다.
    sealed class LobbyMaps
    {
        public readonly MapInfo[] Options;
        public MapInfo Current { get; private set; }
        public int HostId { get; private set; }
        public bool Confirmed { get; private set; }
        public bool Open { get; private set; }
        public bool Pending => requestedId != null;
        private string requestedId;

        public LobbyMaps(MapInfo[] options)
        {
            Options = options ?? Array.Empty<MapInfo>();
        }

        public void Sync(Packet room, int me)
        {
            HostId = room.HostId;
            Current = Array.Find(Options, map => map.Id == room.MapId);
            Confirmed = room.MapConfirmed;
            if (HostId != me || (Pending && Confirmed && requestedId == room.MapId))
                Close();
        }

        public bool CanChoose(Player member) =>
            member != null && member.Id == HostId && !member.Ready && Options.Length > 0 && !Pending;

        public void Toggle(Player member)
        {
            if (CanChoose(member)) Open = !Open;
        }

        public Packet Select(MapInfo map)
        {
            requestedId = map.Id;
            return new Packet { Type = "selectMap", MapId = map.Id };
        }

        public void Close()
        {
            Open = false;
            requestedId = null;
        }
    }
}
