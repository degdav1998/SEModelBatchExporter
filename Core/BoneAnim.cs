using System.Numerics;

namespace SEModelBatchExporter.Core
{
    public class BoneAnim
    {
        public string Name { get; set; } = "";
        public List<Keyframe<Vector3>> PosKeys { get; set; } = new List<Keyframe<Vector3>>();
        public List<Keyframe<Quaternion>> RotKeys { get; set; } = new List<Keyframe<Quaternion>>();
        public List<Keyframe<Vector3>> ScaleKeys { get; set; } = new List<Keyframe<Vector3>>();
    }
}