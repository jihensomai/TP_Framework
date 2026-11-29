using AspCoreFirstApp.Data;
using AspCoreFirstApp.Models;
using Microsoft.EntityFrameworkCore;

namespace AspCoreFirstApp.Services
{
    public record RentalResult(bool Success, string? Error = null);

    /// <summary>
    /// TP3 - Location d'un film : opération qui touche DEUX bases de données
    ///   1) CinemaDb       : Movie.IsAvailable = false   (ApplicationDbContext)
    ///   2) CinemaRentalDb : nouvelle ligne Rental       (RentalDbContext)
    /// Deux SaveChanges sur deux bases = deux transactions distinctes : l'opération
    /// n'est PLUS atomique. On la sécurise par :
    ///   - la concurrence optimiste (IsAvailable est un jeton de concurrence) ;
    ///   - une compensation (on remet le film disponible si l'étape 2 échoue).
    /// </summary>
    public class RentalService
    {
        private readonly ApplicationDbContext _catalog;
        private readonly RentalDbContext _rental;
        private readonly ILogger<RentalService> _logger;

        public RentalService(ApplicationDbContext catalog, RentalDbContext rental, ILogger<RentalService> logger)
        {
            _catalog = catalog;
            _rental = rental;
            _logger = logger;
        }

        public async Task<RentalResult> RentAsync(int movieId, int customerId)
        {
            if (!await _rental.Customers.AnyAsync(c => c.Id == customerId))
                return new RentalResult(false, "Client introuvable.");

            var movie = await _catalog.Movies.FirstOrDefaultAsync(m => m.Id == movieId);
            if (movie == null)
                return new RentalResult(false, "Film introuvable.");

            if (!movie.IsAvailable)
                return new RentalResult(false, "Ce film est déjà loué.");

            // Étape 1 : catalogue. UPDATE Movies SET IsAvailable = 0 WHERE Id = @id AND IsAvailable = 1
            movie.IsAvailable = false;
            try
            {
                await _catalog.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // Un autre utilisateur a loué le film entre la lecture et l'écriture
                return new RentalResult(false, "Ce film vient d'être loué par un autre client.");
            }

            // Étape 2 : location (autre base)
            try
            {
                _rental.Rentals.Add(new Rental
                {
                    MovieId = movieId,
                    CustomerId = customerId,
                    RentedAt = DateTime.UtcNow
                });
                await _rental.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Échec de l'enregistrement de la location du film {MovieId}", movieId);

                // Compensation : on annule l'étape 1
                movie.IsAvailable = true;
                try
                {
                    await _catalog.SaveChangesAsync();
                }
                catch (Exception compensationEx)
                {
                    _logger.LogCritical(compensationEx,
                        "Compensation impossible : le film {MovieId} reste indisponible sans location", movieId);
                }
                return new RentalResult(false, "La location n'a pas pu être enregistrée. Le film a été remis disponible.");
            }

            return new RentalResult(true);
        }
    }
}
