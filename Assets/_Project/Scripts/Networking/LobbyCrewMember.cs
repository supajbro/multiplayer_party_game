namespace CouchGuys.Networking
{
    /// <summary>Immutable lobby presentation data, independent of gameplay spawn readiness.</summary>
    public readonly struct LobbyCrewMember
    {
        public readonly Player.RobotColour Colour;
        public readonly ulong SteamId;
        public readonly string Name, CharacterId;
        public readonly bool IsHost, IsLocal, IsReady;

        public LobbyCrewMember(ulong steamId, string name, string characterId, bool host, bool local, bool ready, byte colour = 0)
        {
            Colour = Player.RobotPalette.Validate(colour);
            SteamId = steamId; Name = name; CharacterId = characterId;
            IsHost = host; IsLocal = local; IsReady = ready;
        }
    }
}
