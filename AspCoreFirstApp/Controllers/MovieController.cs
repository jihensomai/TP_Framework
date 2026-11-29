using AspCoreFirstApp.Data;
using AspCoreFirstApp.Models;
using AspCoreFirstApp.Services;
using AspCoreFirstApp.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;

namespace AspCoreFirstApp.Controllers
{
    public class MovieController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly RentalDbContext _rentalDb;
        private readonly RentalService _rentalService;
        private readonly ReviewService _reviewService;

        // TP2 : le contexte est injecté par le conteneur de services
        // TP3 : + contexte de location, service de location, service d'avis (MongoDB)
        public MovieController(ApplicationDbContext db, RentalDbContext rentalDb,
                               RentalService rentalService, ReviewService reviewService)
        {
            _db = db;
            _rentalDb = rentalDb;
            _rentalService = rentalService;
            _reviewService = reviewService;
        }

        // ------------------------------------------------------------------
        // TP2 : Index (lecture depuis la base) + tri dynamique + pagination
        // ------------------------------------------------------------------
        [Route("Movie")]
        [Route("Movie/Index")]
        public async Task<IActionResult> Index(string? sortOrder, int page = 1, int pageSize = 5)
        {
            ViewData["CurrentSort"] = sortOrder;
            ViewData["NameSortParm"] = string.IsNullOrEmpty(sortOrder) ? "name_desc" : "";
            ViewData["GenreSortParm"] = sortOrder == "genre" ? "genre_desc" : "genre";

            IQueryable<Movie> movies = _db.Movies.AsNoTracking().Include(m => m.Genre);

            movies = sortOrder switch
            {
                "name_desc" => movies.OrderByDescending(m => m.Name),
                "genre" => movies.OrderBy(m => m.Genre!.Name).ThenBy(m => m.Name),
                "genre_desc" => movies.OrderByDescending(m => m.Genre!.Name).ThenBy(m => m.Name),
                _ => movies.OrderBy(m => m.Name),
            };

            if (pageSize < 1) pageSize = 5;
            int totalCount = await movies.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            page = Math.Clamp(page, 1, totalPages);

            ViewData["Page"] = page;
            ViewData["PageSize"] = pageSize;
            ViewData["TotalPages"] = totalPages;

            var items = await movies.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
            return View(items);
        }

        // ------------------------------------------------------------------
        // TP3 : Details = film (SQL Server) + avis et note moyenne (MongoDB)
        // ------------------------------------------------------------------
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var viewModel = await BuildDetailsViewModelAsync(id.Value);
            if (viewModel == null) return NotFound();

            return View(viewModel);
        }

        private async Task<MovieDetailsViewModel?> BuildDetailsViewModelAsync(int id, ReviewInputViewModel? newReview = null)
        {
            // 1) SQL Server : le film et son genre
            var movie = await _db.Movies.AsNoTracking()
                .Include(m => m.Genre)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (movie == null) return null;

            var viewModel = new MovieDetailsViewModel
            {
                Movie = movie,
                NewReview = newReview ?? new ReviewInputViewModel(),
                // Clients (base de location) pour le bouton « Louer »
                Customers = await _rentalDb.Customers.AsNoTracking()
                    .OrderBy(c => c.Name)
                    .Select(c => new SelectListItem { Text = c.Name, Value = c.Id.ToString() })
                    .ToListAsync()
            };

            // 2) MongoDB : les avis et la note moyenne
            try
            {
                viewModel.Reviews = await _reviewService.GetByMovieAsync(id);
                viewModel.AverageRating = await _reviewService.GetAverageRatingAsync(id);
            }
            catch (Exception ex) when (ex is TimeoutException || ex is MongoException)
            {
                viewModel.ReviewsError = "Les avis sont indisponibles (MongoDB ne répond pas).";
            }

            return viewModel;
        }

        // ------------------------------------------------------------------
        // TP3 : location d'un film (deux bases) via RentalService
        // ------------------------------------------------------------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Rent(int id, int customerId)
        {
            var result = await _rentalService.RentAsync(id, customerId);

            if (result.Success)
                TempData["RentSuccess"] = "Le film a été loué avec succès.";
            else
                TempData["RentError"] = result.Error;

            return RedirectToAction(nameof(Details), new { id });
        }

        // ------------------------------------------------------------------
        // TP3 : formulaire « Donner un avis » (insertion dans MongoDB)
        // ------------------------------------------------------------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddReview(int id, [Bind(Prefix = "NewReview")] ReviewInputViewModel input)
        {
            if (!await _db.Movies.AnyAsync(m => m.Id == id)) return NotFound();

            if (!ModelState.IsValid)
            {
                var viewModel = await BuildDetailsViewModelAsync(id, input);
                return View(nameof(Details), viewModel);
            }

            var review = new Review
            {
                MovieId = id,
                CustomerName = input.CustomerName,
                Rating = input.Rating,
                Comment = input.Comment,
                // Champs facultatifs : absents du document s'ils ne sont pas renseignés
                Tags = string.IsNullOrWhiteSpace(input.Tags)
                    ? null
                    : input.Tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                Spoiler = input.Spoiler ? true : null,
                Language = string.IsNullOrWhiteSpace(input.Language) ? null : input.Language,
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                await _reviewService.InsertAsync(review);
                TempData["ReviewSuccess"] = "Merci, votre avis a été enregistré.";
            }
            catch (Exception ex) when (ex is TimeoutException || ex is MongoException)
            {
                TempData["ReviewError"] = "Impossible d'enregistrer l'avis (MongoDB ne répond pas).";
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // ------------------------------------------------------------------
        // TP2 : CRUD - Create
        // ------------------------------------------------------------------
        public IActionResult Create()
        {
            LoadGenres();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,GenreId")] Movie movie)
        {
            if (!ModelState.IsValid)
            {
                LoadGenres(movie.GenreId);
                return View(movie);
            }

            // TP3 : IsAvailable n'est pas saisi par l'utilisateur (absent du [Bind]) -> true à la création
            movie.IsAvailable = true;

            _db.Movies.Add(movie);
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // ------------------------------------------------------------------
        // TP2 : CRUD - Edit (GET + POST)   (TP1 Q4 : routage par attribut)
        // ------------------------------------------------------------------
        [HttpGet("Movie/Edit/{id:int}")]
        public async Task<IActionResult> Edit(int id)
        {
            var movie = await _db.Movies.FindAsync(id);
            if (movie == null) return NotFound();

            LoadGenres(movie.GenreId);
            return View(movie);
        }

        [HttpPost("Movie/Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,GenreId,IsAvailable")] Movie movie)
        {
            if (id != movie.Id) return NotFound();

            if (!ModelState.IsValid)
            {
                LoadGenres(movie.GenreId);
                return View(movie);
            }

            try
            {
                _db.Update(movie);
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _db.Movies.AnyAsync(m => m.Id == id)) return NotFound();
                throw;
            }
            return RedirectToAction(nameof(Index));
        }

        // ------------------------------------------------------------------
        // TP2 : CRUD - Delete (confirmation GET puis suppression POST)
        // ------------------------------------------------------------------
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var movie = await _db.Movies.AsNoTracking()
                .Include(m => m.Genre)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (movie == null) return NotFound();

            return View(movie);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var movie = await _db.Movies.FindAsync(id);
            if (movie != null)
            {
                _db.Movies.Remove(movie);
                await _db.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        private void LoadGenres(object? selectedGenre = null)
        {
            ViewData["GenreId"] = new SelectList(
                _db.Genres.AsNoTracking().OrderBy(g => g.Name).ToList(), "Id", "Name", selectedGenre);
        }

        // ==================================================================
        // TP1 (données statiques) : ByRelease, ViewModel, CustomerDetails
        // ==================================================================
        private static readonly List<Movie> StaticMovies = new List<Movie>
        {
            new Movie { Id = 1, Name = "Inception" },
            new Movie { Id = 2, Name = "The Matrix" },
            new Movie { Id = 3, Name = "Interstellar" },
            new Movie { Id = 4, Name = "Blade Runner 2049" },
        };

        private static readonly List<Customer> StaticCustomers = new List<Customer>
        {
            new Customer { Id = 1, Name = "Amal" },
            new Customer { Id = 2, Name = "Youssef" },
            new Customer { Id = 3, Name = "Sarra" },
        };

        // Réservations : (MovieId, CustomerId)
        private static readonly List<(int MovieId, int CustomerId)> Reservations = new()
        {
            (1, 1), (1, 2), (2, 3), (3, 1), (3, 3),
        };

        // TP1 Q1 -> Q4 : /Movie/released/2020/03 et /Movie/released/2020
        //  - Q2 : "?" rend month optionnel (int? month)
        //  - Q3 : contraintes year:int:length(4) et month:int:range(1,12)
        [Route("Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}")]
        public IActionResult ByRelease(int year, int? month)
        {
            return month.HasValue
                ? Content($"Films sortis en {month:00}/{year}")
                : Content($"Films sortis en {year} (tous les mois)");
        }

        // TP1 Q5 : un film + la liste des clients qui l'ont réservé (/Movie/MovieCustomers/1)
        public IActionResult MovieCustomers(int id)
        {
            var movie = StaticMovies.FirstOrDefault(m => m.Id == id);
            if (movie == null) return NotFound();

            var viewModel = new MovieCustomerViewModel
            {
                Movie = movie,
                Customers = Reservations
                    .Where(r => r.MovieId == id)
                    .Select(r => StaticCustomers.First(c => c.Id == r.CustomerId))
                    .ToList()
            };
            return View(viewModel);
        }

        // TP1 Q6 : /Movie/CustomerDetails/2
        public IActionResult CustomerDetails(int id)
        {
            var customer = StaticCustomers.FirstOrDefault(c => c.Id == id);
            if (customer == null) return Content("Client introuvable");
            return Content(customer.Name);
        }
    }
}
