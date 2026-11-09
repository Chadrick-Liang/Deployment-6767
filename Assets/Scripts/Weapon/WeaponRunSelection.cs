
public static class WeaponRunSelection
{
    public static WeaponData SelectedWeapon { get; private set; }

    public static void SelectWeapon(WeaponData weapon)
    {
        SelectedWeapon = weapon;
    }

    public static void Clear()
    {
        SelectedWeapon = null;
    }
}
