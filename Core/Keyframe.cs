namespace SEModelBatchExporter.Core
{
    public readonly record struct Keyframe<T>(int Frame, T Value);
}