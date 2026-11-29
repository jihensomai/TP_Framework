using AspCoreFirstApp.Models;

namespace AspCoreFirstApp.ViewModels
{
    // Q5 : un ViewModel regroupe plusieurs modèles pour une seule vue
    public class MovieCustomerViewModel
    {
        public Movie Movie { get; set; } = new Movie();
        public List<Customer> Customers { get; set; } = new List<Customer>();
    }
}
