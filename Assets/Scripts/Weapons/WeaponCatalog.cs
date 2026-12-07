namespace CoopGame
{
    /// <summary>Secondary weapons (the wrench is always the main weapon and isn't listed here).</summary>
    public enum WeaponId : byte
    {
        None = 0,
        Pistol = 1,
        ShockWhip = 2,
        Grenade = 3,
        Shotgun = 4,
        RocketLauncher = 5,
        CharmRobot = 6,
        DiscLauncher = 7,
        Freezer = 8,
        // Future weapons: add an id here, a PlayerWeapon component on the Player prefab, and a slot below.
    }

    /// <summary>The 8 slots of the weapon select panel (TAB). Empty slots show as "—".</summary>
    public static class WeaponCatalog
    {
        public readonly struct Slot
        {
            public readonly WeaponId Id;
            /// <summary>Name in the selected language (String Table UI, key weapon.name.<see cref="WeaponId"/>).</summary>
            public string Name => WeaponCatalog.NameOf(Id);

            public Slot(WeaponId id) => Id = id;

            public bool IsEmpty => Id == WeaponId.None;
        }

        /// <summary>The wrench (main weapon) in the selected language.</summary>
        public static string MainWeaponName => L10n.Get("weapon.name.Wrench");

        public static readonly Slot[] Slots =
        {
            new(WeaponId.Pistol),
            new(WeaponId.ShockWhip),
            new(WeaponId.Grenade),
            new(WeaponId.Shotgun),
            new(WeaponId.RocketLauncher),
            new(WeaponId.CharmRobot),
            new(WeaponId.DiscLauncher),
            new(WeaponId.Freezer),
        };

        public static string NameOf(WeaponId id) => id == WeaponId.None ? "—" : L10n.Get("weapon.name." + id);
    }
}
