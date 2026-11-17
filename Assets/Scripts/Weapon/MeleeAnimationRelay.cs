using UnityEngine;

public class MeleeAnimationRelay : MonoBehaviour
{
    private WeaponShoot weaponShoot;

    private void Awake()
    {
        // Body and Weapon are siblings, so search from the Player root.
        weaponShoot = transform.root.GetComponentInChildren<WeaponShoot>(true);

        if (weaponShoot == null)
        {
            Debug.LogError("[MeleeAnimationRelay] WeaponShoot not found!");
        }
    }

    // Called by an Animation Event at the moment the wrench hits.
    public void MeleeHit()
    {
        if (weaponShoot != null)
            weaponShoot.ApplyMeleeDamage();
    }

    // Called by an Animation Event at the end of the swing.
    public void MeleeFinished()
    {
        if (weaponShoot != null)
            weaponShoot.FinishMeleeAttack();
    }
}
