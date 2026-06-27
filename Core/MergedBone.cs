using System.Numerics;

namespace SEModelBatchExporter.Core
{
    public class MergedBone
    {
        public string Name { get; set; } = "";
        public int ParentIndex { get; set; } = -1;
        public Vector3 LocalPosition { get; set; } = Vector3.Zero;
        public Quaternion LocalRotation { get; set; } = Quaternion.Identity;
        public Vector3 Scale { get; set; } = Vector3.One;
    }
}