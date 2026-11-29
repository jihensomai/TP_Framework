namespace AspCoreFirstApp.Models
{
    public class Movie
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int GenreId { get; set; }
        public Genre? Genre { get; set; }

        // TP2 - Partie avancée
        public bool IsAvailable { get; set; } = true;
    }
}
