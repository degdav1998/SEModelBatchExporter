namespace SEModelBatchExporter.Core
{
    public class SEAnim
    {
        public string Name { get; set; } = "";
        public float Framerate { get; set; }
        public uint FrameCount { get; set; }
        public List<BoneAnim> Bones { get; set; } = new List<BoneAnim>();
        public List<Note> Notes { get; set; } = new List<Note>();
    }
}