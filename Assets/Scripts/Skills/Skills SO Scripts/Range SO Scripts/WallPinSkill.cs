using UnityEngine;

[CreateAssetMenu(
    fileName = "NewWallPinSkill",
    menuName = "Skills/Wall Pin"
)]
public class WallPinSkill : SkillData
{
    [Header("Stun Duration Per Level")]
    [Min(0f)]
    public float[] stunDurationPerLevel = { 0.5f, 1f, 1.5f };

    [Header("Wall Detection")]
    [Min(0.1f)]
    public float wallDetectionDistance = 3f;

    public override void Apply(PlayerSkillManager manager, int level)
    {
        if (level == 0)
        {
            manager.SetWallPin(0f, wallDetectionDistance);
            return;
        }

        if (stunDurationPerLevel == null ||
            stunDurationPerLevel.Length == 0)
        {
            manager.SetWallPin(0f, wallDetectionDistance);
            return;
        }

        int index = Mathf.Clamp(
            level - 1,
            0,
            stunDurationPerLevel.Length - 1
        );

        float duration = stunDurationPerLevel[index];

        manager.SetWallPin(duration, wallDetectionDistance);
    }
}
