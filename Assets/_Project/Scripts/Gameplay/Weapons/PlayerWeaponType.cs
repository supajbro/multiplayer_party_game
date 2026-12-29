namespace CouchGuys.Gameplay.Weapons
{
    public enum PlayerWeaponType : byte
    {
        Pistol = 0,
        AssaultRifle = 1,
        Shotgun = 2,
        GrappleGun = 3,
        RocketLauncher = 4,
        BaseballBat = 5,
        // Inventory IDs 6-8 belong to healing items.
        BalloonGun = 9,
        GnomeRailgun = 10,
        Grillnade = 11,
        // Keep clear of existing healing inventory IDs (6-8).
        Jetpack = 100
    }
}
