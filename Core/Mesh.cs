namespace SEModelBatchExporter.Core
{
    public class Mesh
    {
        public List<Vertex> Vertices { get; set; } = new List<Vertex>();
        public List<Face> Faces { get; set; } = new List<Face>();
        public int MaterialRefIndex { get; set; } = -1;
    }
}