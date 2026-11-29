using AspCoreFirstApp.Models;
using AspCoreFirstApp.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AspCoreFirstApp.Controllers
{
    public class MovieController : Controller
    {
        // Données statiques (pas encore de base de données dans le TP1)
        private static readonly List<Movie> Movies = new List<Movie>
        {
            new Movie { Id = 1, Name = "Inception" },
            new Movie { Id = 2, Name = "The Matrix" },
            new Movie { Id = 3, Name = "Interstellar" },
            new Movie { Id = 4, Name = "Blade Runner 2049" },
        };

        private static readonly List<Customer> Customers = new List<Customer>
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

        // Q4 : routage par attributs (/Movie et /Movie/Index)
        // GET
        [Route("Movie")]
        [Route("Movie/Index")]
        public IActionResult Index()
        {
            return View(Movies);
        }

        // Q7 : page de détails d'un film (/Movie/Details/1, routage conventionnel)
        public IActionResult Details(int id)
        {
            var movie = Movies.FirstOrDefault(m => m.Id == id);
            if (movie == null) return NotFound();
            return View(movie);
        }

        // /Movie/Edit/1  (Q4 : routage par attribut)
        [Route("Movie/Edit/{id:int}")]
        public IActionResult Edit(int id)
        {
            return Content("Test Id" + id);
        }

        // Q1 -> Q4 : /Movie/released/2020/03 et /Movie/released/2020
        //  - Q2 : "?" rend month optionnel (int? month)
        //  - Q3 : contraintes year:int:length(4) et month:int:range(1,12)
        [Route("Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}")]
        public IActionResult ByRelease(int year, int? month)
        {
            return month.HasValue
                ? Content($"Films sortis en {month:00}/{year}")
                : Content($"Films sortis en {year} (tous les mois)");
        }

        // Q5 : un film + la liste des clients qui l'ont réservé (/Movie/MovieCustomers/1)
        public IActionResult MovieCustomers(int id)
        {
            var movie = Movies.FirstOrDefault(m => m.Id == id);
            if (movie == null) return NotFound();

            var viewModel = new MovieCustomerViewModel
            {
                Movie = movie,
                Customers = Reservations
                    .Where(r => r.MovieId == id)
                    .Select(r => Customers.First(c => c.Id == r.CustomerId))
                    .ToList()
            };
            return View(viewModel);
        }

        // Q6 : /Movie/CustomerDetails/2
        public IActionResult CustomerDetails(int id)
        {
            var customer = Customers.FirstOrDefault(c => c.Id == id);
            if (customer == null) return Content("Client introuvable");
            return Content(customer.Name ?? "");
        }
    }
}
