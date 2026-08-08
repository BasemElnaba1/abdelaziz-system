namespace HossamFullAuth.Models
{
    public class ApplicationLog : BaseModel
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public string Data { get; set; }
        public string Url { get; set; }
        public string Ip { get; set; }
    }
}
