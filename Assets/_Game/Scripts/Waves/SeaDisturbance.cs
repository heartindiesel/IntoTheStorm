using UnityEngine;

public struct SeaDisturbance
{
    public bool whirlpool;
    public Vector2 centre, direction;
    public float radius, span, amplitude, speed, amplitudeVelocity, phase;

    public void Sample(Vector3 position, out float height, out Vector2 gradient, out float verticalVelocity)
    {
        height = verticalVelocity = 0f;
        gradient = Vector2.zero;
        Vector2 offset = new Vector2(position.x, position.z) - centre;
        float size = Mathf.Max(0.1f, radius);
        if (whirlpool)
        {
            float q = offset.sqrMagnitude / (size * size);
            if (q >= 1f) return;
            float blend = 1f - q;
            float denominator = 1f + 2f * q;
            height = amplitude * blend * blend * blend / denominator;
            gradient = offset * (-2f * amplitude * blend * blend * (3f * denominator + 2f * blend) /
                (size * size * denominator * denominator));

            Vector2 local = offset / size;
            const float winding = 8f;
            float angle = winding * q + phase;
            float cosine = Mathf.Cos(angle);
            float sine = Mathf.Sin(angle);
            float real = local.x * local.x - local.y * local.y;
            float imaginary = 2f * local.x * local.y;
            float spiral = real * cosine - imaginary * sine;
            float phaseSlope = -real * sine - imaginary * cosine;
            Vector2 spiralGradient = new Vector2(local.x * cosine - local.y * sine,
                -local.y * cosine - local.x * sine) * (2f / size);
            Vector2 qGradient = local * (2f / size);
            float rippleScale = Mathf.Min(8f, Mathf.Abs(amplitude) * .6f);
            float envelope = rippleScale * blend * blend * blend;
            height += envelope * spiral;
            gradient += envelope * spiralGradient + qGradient *
                (envelope * winding * phaseSlope - 3f * rippleScale * blend * blend * spiral);
            verticalVelocity = envelope * phaseSlope * speed - Vector2.Dot(gradient, direction);
            return;
        }
        float along = Vector2.Dot(offset, direction) / size;
        Vector2 side = new Vector2(-direction.y, direction.x);
        float across = Vector2.Dot(offset, side) / Mathf.Max(0.1f, span);
        if (Mathf.Abs(along) >= 1f || Mathf.Abs(across) >= 1f) return;
        float longitudinal = 0.5f + 0.5f * Mathf.Cos(Mathf.PI * along);
        float lateral = 0.5f + 0.5f * Mathf.Cos(Mathf.PI * across);
        float slope = -0.5f * Mathf.PI * Mathf.Sin(Mathf.PI * along) / size;
        float sideSlope = -0.5f * Mathf.PI * Mathf.Sin(Mathf.PI * across) / Mathf.Max(0.1f, span);
        height = amplitude * longitudinal * lateral;
        gradient = amplitude * (direction * slope * lateral + side * sideSlope * longitudinal);
        verticalVelocity = -speed * Vector2.Dot(gradient, direction) + amplitudeVelocity * longitudinal * lateral;
    }
}
