using UnityEngine;

/// <summary>
/// Builds simple particle systems in code (sparks, steam, debris) so effects need no extra assets.
/// All systems simulate in world space and start stopped; call Emit / EmitAt to use them.
/// </summary>
public static class ParticleFactory
{
    private static Material softMaterial;

    /// <summary>Unlit material with a soft round texture (steam, smoke).</summary>
    private static Material SoftMaterial
    {
        get
        {
            if (softMaterial == null && Telegraph.UnlitMaterial != null)
                softMaterial = new Material(Telegraph.UnlitMaterial) { name = "Soft Particle (runtime)", mainTexture = ProceduralSprites.SoftCircle.texture };
            return softMaterial;
        }
    }

    /// <summary>Short bright streaks that fall with gravity.</summary>
    public static ParticleSystem Sparks(Transform parent, Color hot, Color cool, string sortingLayer, int order)
    {
        ParticleSystem ps = Create("Sparks", parent);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 7.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
        main.startColor = new ParticleSystem.MinMaxGradient(hot, cool);
        main.gravityModifier = 1.4f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, 0.7f));

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.08f;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.018f;
        r.lengthScale = 1.2f;
        r.sharedMaterial = Telegraph.UnlitMaterial;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        return ps;
    }

    /// <summary>Glowing orbs (like the enemy bullet glow) that burst out, fall a little and shrink.</summary>
    public static ParticleSystem GlowOrbs(Transform parent, Texture glowTexture, Color hot, Color cool, string sortingLayer, int order)
    {
        ParticleSystem ps = Create("GlowSparks", parent);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startColor = new ParticleSystem.MinMaxGradient(hot, cool);
        main.gravityModifier = 0.9f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, 0.5f));

        var r = ps.GetComponent<ParticleSystemRenderer>();
        Material m = Telegraph.UnlitMaterial != null ? new Material(Telegraph.UnlitMaterial) : null;
        if (m != null) { m.name = "Glow Orb (runtime)"; m.mainTexture = glowTexture != null ? glowTexture : ProceduralSprites.SoftCircle.texture; }
        r.sharedMaterial = m;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        return ps;
    }

    /// <summary>Soft puffs that rise, grow and fade.</summary>
    public static ParticleSystem Steam(Transform parent, Color color, string sortingLayer, int order)
    {
        ParticleSystem ps = Create("Steam", parent);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startColor = color;
        main.gravityModifier = -0.15f;   // drifts upward

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.05f;
        shape.arc = 120f;
        shape.rotation = new Vector3(0f, 0f, 30f);   // mostly upward

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, 0.25f));

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = SoftMaterial;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        return ps;
    }

    /// <summary>Small chunks thrown out and falling back down.</summary>
    public static ParticleSystem Debris(Transform parent, Color color, string sortingLayer, int order)
    {
        ParticleSystem ps = Create("Debris", parent);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = color;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 2.2f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white, 0.75f));

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Telegraph.UnlitMaterial;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        return ps;
    }

    /// <summary>Emits count particles at a world position.</summary>
    public static void EmitAt(ParticleSystem ps, Vector2 position, int count)
    {
        if (ps == null || count <= 0) return;
        var p = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = true };
        ps.Emit(p, count);
    }

    private static ParticleSystem Create(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        // Undo any parent scale so sizes are in world units.
        Vector3 ls = parent != null ? parent.lossyScale : Vector3.one;
        go.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), 1f);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        var em = ps.emission;
        em.rateOverTime = 0f;
        return ps;
    }

    private static Gradient Fade(Color c, float holdUntil)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
        return g;
    }
}
