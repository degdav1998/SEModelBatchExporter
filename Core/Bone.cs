using System.Numerics;

namespace SEModelBatchExporter.Core
{
    public class Bone
    {
        public string Name { get; set; } = "";
        public int ParentIndex { get; set; }
        public Vector3 LocalPosition { get; set; } = Vector3.Zero;
        public Quaternion LocalRotation { get; set; } = Quaternion.Identity;
        public Vector3 Scale { get; set; } = Vector3.One;
    }
}