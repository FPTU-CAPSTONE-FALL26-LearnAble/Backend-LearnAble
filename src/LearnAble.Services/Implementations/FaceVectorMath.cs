namespace LearnAble.BE.Services.Implementations;

public static class FaceVectorMath
{
    public const int Dimensions = 128;
    public static float[] Normalize(float[] vector)
    {
        if (vector.Length != Dimensions || vector.Any(v => !float.IsFinite(v)))
            throw new InvalidOperationException("Invalid face vector.");
        var norm = Math.Sqrt(vector.Sum(v => (double)v * v));
        if (norm < 1e-10) throw new InvalidOperationException("Invalid face vector.");
        return vector.Select(v => (float)(v / norm)).ToArray();
    }
    public static float[] Average(IReadOnlyList<float[]> vectors)
    {
        if (vectors.Count == 0) throw new InvalidOperationException("No face vectors.");
        var result = new float[Dimensions];
        foreach (var vector in vectors)
        {
            var normalized = Normalize(vector);
            for (var i = 0; i < Dimensions; i++) result[i] += normalized[i] / vectors.Count;
        }
        return Normalize(result);
    }
    public static double Cosine(float[] left, float[] right)
    {
        left = Normalize(left); right = Normalize(right);
        return Math.Clamp(left.Select((v, i) => (double)v * right[i]).Sum(), -1, 1);
    }
}
