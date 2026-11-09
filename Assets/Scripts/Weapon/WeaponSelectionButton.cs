
using UnityEngine;
using UnityEngine.SceneManagement;

public class WeaponSelectionButton : MonoBehaviour
{
    [SerializeField] private WeaponData weapon;
    [SerializeField] private string gameplaySceneName = "Game";

    public void SelectAndStart()
    {
        if (weapon == null)
            return;

        WeaponRunSelection.SelectWeapon(weapon);

        SceneManager.LoadScene(gameplaySceneName);
    }
}
