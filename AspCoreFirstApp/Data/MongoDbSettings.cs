namespace AspCoreFirstApp.Data
{
    // Section "MongoDb" de appsettings.json
    public class MongoDbSettings
    {
        public string ConnectionString { get; set; } = "mongodb://localhost:27017";
        public string DatabaseName { get; set; } = "CinemaReviewsDb";
        public string ReviewsCollection { get; set; } = "reviews";
    }
}
