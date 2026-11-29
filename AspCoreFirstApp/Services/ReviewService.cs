using AspCoreFirstApp.Data;
using AspCoreFirstApp.Models;
using MongoDB.Driver;

namespace AspCoreFirstApp.Services
{
    /// <summary>
    /// TP3 - Avis clients stockés dans MongoDB (collection "reviews").
    /// </summary>
    public class ReviewService
    {
        private readonly IMongoCollection<Review> _reviews;

        public ReviewService(IMongoDatabase database, MongoDbSettings settings)
        {
            _reviews = database.GetCollection<Review>(settings.ReviewsCollection);
        }

        // Récupérer tous les avis d'un film
        public async Task<List<Review>> GetByMovieAsync(int movieId)
            => await _reviews.Find(r => r.MovieId == movieId)
                             .SortByDescending(r => r.CreatedAt)
                             .ToListAsync();

        // Insérer un avis
        public Task InsertAsync(Review review)
            => _reviews.InsertOneAsync(review);

        // Moyenne des notes (pipeline d'agrégation : $match puis $group / $avg)
        public async Task<double?> GetAverageRatingAsync(int movieId)
        {
            var result = await _reviews.Aggregate()
                .Match(r => r.MovieId == movieId)
                .Group(r => r.MovieId, g => new { Average = g.Average(r => r.Rating) })
                .FirstOrDefaultAsync();

            return result?.Average;
        }
    }
}
