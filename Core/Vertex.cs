using System.Numerics;

namespace SEModelBatchExporter.Core
{
    public class Vertex
    {
        public Vector3 Position { get; set; }
        public Vector3 Normal { get; set; }
        public Vector2 UV { get; set; }
        public List<SkinWeight> Weights { get; set; } = new List<SkinWeight>();
    }
}