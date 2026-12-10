namespace FpsGame.Weapons
{
    /// <summary>
    /// High-level weapon categories designed to support Level 1 (Crowbar, Mine)
    /// and future story missions (Rifles, RPG, Pistols, Anti-Drone gear).
    /// </summary>
    public enum WeaponCategory
    {
        Melee = 0,
        Explosive = 1,
        Primary = 2,
        Secondary = 3,
        Launcher = 4,
        Utility = 5
    }
}
