namespace SEModelBatchExporter.Core
{
    public class SEModel
    {
        public List<Bone> Bones { get; set; } = new List<Bone>();
        public List<Mesh> Meshes { get; set; } = new List<Mesh>();
        public List<string> Materials { get; set; } = new List<string>();
    }
}