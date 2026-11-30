using UnityEngine;

[CreateAssetMenu(
    fileName = "NewDeflectSkill",
    menuName = "Skills/Deflect"
)]
public class DeflectSkill : SkillData
{
    private void OnValidate()
    {
        maxLevel = 1;
    }

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        manager.SetDeflectUnlocked(level > 0);
    }
}
