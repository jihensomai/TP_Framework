var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

// ---------------------------------------------------------------------------
// TP1 - Q1/Q2/Q3 : routage CONVENTIONNEL pour /Movie/released/2020/03
// (route spécifique déclarée AVANT la route par défaut)
//   Q1 : "Movie/released/{year}/{month}"
//   Q2 : "Movie/released/{year}/{month?}"        -> month optionnel
//   Q3 : contraintes year:int:length(4) et month:int:range(1,12)
// Depuis la Q4, l'action ByRelease utilise un attribut [Route] : une action
// routée par attribut n'est plus atteignable par une route conventionnelle,
// c'est pourquoi cette route est laissée en commentaire.
// ---------------------------------------------------------------------------
// app.MapControllerRoute(
//     name: "byRelease",
//     pattern: "Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}",
//     defaults: new { controller = "Movie", action = "ByRelease" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Q4 : active explicitement le routage par attributs ([Route], [HttpGet]...)
app.MapControllers();

app.Run();
