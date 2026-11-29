# Documentation – TP Frameworks de développement (ASP.NET Core MVC)

Projet : **AspCoreFirstApp** (ASP.NET Core MVC, .NET 10, EF Core 10, SQL Server, MongoDB)

Le projet évolue d'un TP à l'autre (TP2 et TP3 sont la suite du TP1). Chaque TP a son commit et son **tag git** :

| Tag | Contenu | Voir l'état du code |
|---|---|---|
| `tp1` | MVC, routage conventionnel / par attributs, ViewModel, interfaces Razor | `git checkout tp1` |
| `tp2` | EF Core Code First, migrations, CRUD, tri/pagination, 2ᵉ DbContext, connexion MongoDB | `git checkout tp2` |
| `tp3` | Relations Fluent, seed (HasData + JSON), clients, location sur 2 bases, avis MongoDB | `git checkout tp3` (= `main`) |

> Revenir à la dernière version : `git checkout main`

---

## 0. Installation et lancement

### 0.1 Prérequis
- .NET SDK 10
- SQL Server (instance par défaut `MSSQLSERVER`, accessible via `localhost`)
- MongoDB local (`mongodb://localhost:27017`)
- Outil EF : `dotnet tool install --global dotnet-ef --version 10.*`

### 0.2 Démarrer les bases
```powershell
# PowerShell en ADMINISTRATEUR
net start MSSQLSERVER
net start MongoDB          # si MongoDB est installé comme service
```

> Si vous utilisez **LocalDB** au lieu de SQL Server, remplacez `Server=localhost` par
> `Server=(localdb)\\mssqllocaldb` dans `appsettings.json`.

### 0.3 Créer les bases (migrations)
Depuis le dossier `AspCoreFirstApp/` :
```powershell
dotnet ef database update --context ApplicationDbContext   # base CinemaDb (catalogue)
dotnet ef database update --context RentalDbContext        # base CinemaRentalDb (location)
```
MongoDB n'a **pas** de migration : la base `CinemaReviewsDb` et la collection `reviews` sont créées automatiquement au premier insert.

### 0.4 Lancer
```powershell
dotnet run
```
Puis ouvrir l'URL affichée (ex. `http://localhost:5147`). Menu : **Films**, **Genres**, **Clients**.

### 0.5 Structure du projet
```
AspCoreFirstApp/
├── Controllers/      MovieController, GenreController, CustomerController
├── Models/           Movie, Genre, Customer, MembershipType, Rental, Review (MongoDB)
├── ViewModels/       MovieCustomerViewModel, CustomerListItemViewModel,
│                     MovieDetailsViewModel, ReviewInputViewModel
├── Data/             ApplicationDbContext (catalogue), RentalDbContext (location),
│                     MongoDbSettings, Seed/genres.json
├── Services/         RentalService (2 bases SQL), ReviewService (MongoDB)
├── Migrations/
│   ├── Catalog/      migrations de ApplicationDbContext
│   └── Rental/       migrations de RentalDbContext
├── Views/            Movie/, Genre/, Customer/, Shared/
└── wwwroot/images/movies/   affiches des films ({Id}.jpg), facultatif
```

---

## 1. TP1 – ASP.NET Core MVC et systèmes de routage

### 1.1 Le pattern MVC
- **Model** : classes de données + règles de validation (`Models/Movie.cs`, `Models/Customer.cs`).
- **View** : fichiers Razor `.cshtml` qui génèrent le HTML (`Views/Movie/...`).
- **Controller** : reçoit la requête, récupère les données du modèle et choisit la vue (`Controllers/MovieController.cs`).

### 1.2 Modèle, contrôleur, vue
- `Movie (Id, Name)`, `MovieController.Index()` renvoie une liste de films à la vue, et la vue boucle avec `@foreach` sur `Model`.
- `Edit(int id)` renvoie `Content("Test Id" + id)` → `/Movie/Edit/1` affiche `Test Id1`.

### 1.3 Routage conventionnel (`MapControllerRoute`)
`{controller=Home}/{action=Index}/{id?}` :
1. 1ᵉʳ segment = contrôleur (`/Movie` → `MovieController`)
2. 2ᵉ segment = action (`/Movie/Index` → `Index()`), `Index` par défaut
3. 3ᵉ segment = paramètre (`id`)

### Q1 – Action `ByRelease` : `/Movie/released/2020/03`

**Routage conventionnel** (`Program.cs`, déclaré **avant** la route `default`) :
```csharp
app.MapControllerRoute(
    name: "byRelease",
    pattern: "Movie/released/{year}/{month}",
    defaults: new { controller = "Movie", action = "ByRelease" });
```
**Routage par attribut** :
```csharp
[Route("Movie/released/{year}/{month}")]
public IActionResult ByRelease(int year, int month)
    => Content($"Films sortis en {month:00}/{year}");
```

### Q2 – Test avec et sans le mois
| URL | Résultat avec `{month}` |
|---|---|
| `/Movie/released/2020/03` | ✅ `Films sortis en 03/2020` |
| `/Movie/released/2020` | ❌ **404** : aucune route ne correspond car le segment `month` est obligatoire |

**Solution** : rendre le paramètre optionnel avec `?` dans la route et un type nullable dans l'action :
```csharp
[Route("Movie/released/{year}/{month?}")]
public IActionResult ByRelease(int year, int? month)
```
`/Movie/released/2020` renvoie alors `Films sortis en 2020 (tous les mois)`.

### Q3 – Contraintes de type
```csharp
[Route("Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}")]
```
| URL | Résultat |
|---|---|
| `/Movie/released/2020/03` | ✅ 200 |
| `/Movie/released/2020` | ✅ 200 (mois optionnel) |
| `/Movie/released/20/03` | ❌ 404 (année ≠ 4 chiffres) |
| `/Movie/released/2020/13` | ❌ 404 (mois hors de 1..12) |
| `/Movie/released/abcd/03` | ❌ 404 (pas un entier) |

Une contrainte non respectée fait que la route **ne correspond pas**, d'où un 404 (et non une erreur 500 dans l'action).

### Q4 – Routage par attributs pour Index, Edit, ByRelease
```csharp
[Route("Movie")]
[Route("Movie/Index")]
public IActionResult Index() ...

[Route("Movie/Edit/{id:int}")]          // TP2 : [HttpGet(...)] et [HttpPost(...)]
public IActionResult Edit(int id) ...

[Route("Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}")]
public IActionResult ByRelease(int year, int? month) ...
```

**Faut-il ajouter `app.MapControllers()` ?**
- `app.MapControllers()` enregistre les actions qui ont des **attributs de route** (`[Route]`, `[HttpGet]`…), sans route globale.
- `app.MapControllerRoute()` définit une **convention globale**. Il enregistre aussi les contrôleurs, **y compris** les actions routées par attribut.
- **Vérifié dans le projet** : en commentant `app.MapControllers()`, `/Movie/released/2020/03` répond toujours **200**, car `MapControllerRoute` est présent.
- `MapControllers()` devient **obligatoire** quand on n'a **aucune** route conventionnelle (cas typique d'une Web API). On l'a ajouté dans `Program.cs` pour rendre l'intention explicite.
- ⚠️ Une action routée par attribut **n'est plus accessible par les routes conventionnelles**. C'est pour cela que la route `byRelease` de `Program.cs` est laissée en commentaire.

**Comparaison**

| Critère | Routage par attributs | Routage conventionnel |
|---|---|---|
| Lisibilité | La route est écrite à côté de l'action, donc visible immédiatement | Il faut lire `Program.cs` pour savoir quelle URL mène à quelle action |
| Granularité | Une URL précise par action (`released/{year}/{month}`), plusieurs routes par action possibles | Une règle générale pour tout le monde, les cas particuliers demandent des routes spécifiques |
| Maintenance | Renommer une action ne casse pas l'URL, mais les routes sont dispersées dans tous les contrôleurs | Centralisé dans un seul fichier, mais l'ordre des routes compte et les conflits sont plus difficiles à voir |
| API vs vues | Standard pour les **API REST** (`[HttpGet("api/movies/{id}")]`) | Adapté aux **applications MVC à vues** (`/Controller/Action/id`) |
| Inconvénient | Plus verbeux, répétition des préfixes (sauf `[Route]` sur le contrôleur) | Moins flexible pour des URL « jolies » ou non standard |

### Q5 – ViewModel `MovieCustomerViewModel`
```csharp
public class MovieCustomerViewModel
{
    public Movie Movie { get; set; }
    public List<Customer> Customers { get; set; }
}
```
- Action : `MovieController.MovieCustomers(int id)` → `/Movie/MovieCustomers/1`
- Vue : `Views/Movie/MovieCustomers.cshtml` avec `@model MovieCustomerViewModel` affiche le nom du film puis la liste des clients.

**Pourquoi pas `@model Movie` et `@model List<Customer>` dans la même vue ?**
Une vue Razor est **fortement typée par un seul type** : une seule directive `@model` est autorisée, et `View(model)` ne transmet **qu'un seul objet**. Le ViewModel **regroupe plusieurs modèles** dans un seul objet adapté à la page. On évite `ViewBag`/`ViewData` (non typés, sans IntelliSense, erreurs seulement à l'exécution) et on ne transmet que ce dont la vue a besoin.

### Q6 – `CustomerDetails(int id)`
```csharp
public IActionResult CustomerDetails(int id)
{
    var customer = StaticCustomers.FirstOrDefault(c => c.Id == id);
    if (customer == null) return Content("Client introuvable");
    return Content(customer.Name);
}
```
`/Movie/CustomerDetails/2` → `Youssef`, `/Movie/CustomerDetails/99` → `Client introuvable`.

### Q7 – Interfaces Razor (liste et détails)
- `Views/Movie/Index.cshtml` : **« Liste des Films »**, tableau centré (`max-width` + `margin: 0 auto`), colonnes **ID / Nom / Image**, lignes alternées grises, cellules espacées. Le nom est un lien vers les détails.
- `Views/Movie/Details.cshtml` : **« Détails du Film »**, l'image du film à gauche et une carte alignée à droite avec **ID** et **Nom** en gras.
- Le CSS est écrit **dans la vue** (`<style>`), comme demandé.
- Image : `wwwroot/images/movies/{Id}.jpg`. Si le fichier n'existe pas, le cadre vide s'affiche (avec le nom du film en texte alternatif), comme sur la capture du TP.

---

## 2. TP2 – Entity Framework Core & CRUD

### 2.1 Packages NuGet
`Microsoft.EntityFrameworkCore`, `.Design`, `.SqlServer`, `.Tools` (version 10.0.15).

### 2.2 Chaîne de connexion (`appsettings.json`)
```json
"ConnectionStrings": {
  "DefaultConnection":  "Server=localhost;Database=CinemaDb;Trusted_Connection=True;TrustServerCertificate=True",
  "DefaultConnection2": "Server=localhost;Database=CinemaRentalDb;Trusted_Connection=True;TrustServerCertificate=True"
}
```

### 2.3 DbContext et enregistrement
```csharp
public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }
    public DbSet<Movie> Movies => Set<Movie>();
    public DbSet<Genre> Genres => Set<Genre>();
}
// Program.cs
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
```
On utilise `DbContextOptions<ApplicationDbContext>` (générique) : avec deux contextes, la version non générique ne permet pas à l'injection de dépendances de savoir quelles options donner à quel contexte.

### 2.4 Migrations du catalogue (dans l'ordre)
| Migration | Rôle |
|---|---|
| `InitialCreate` | Tables Movies, Genres, Customers (Id, Name) |
| `SeedGenres` | `HasData` : Action, Drame, Comédie |
| `AddGenreToMovie` | Relation 1–N : colonne `GenreId` + clé étrangère |
| `AddIsAvailableToMovie` | `Movie.IsAvailable` (partie avancée) |
| `CatalogV2` | TP3 : suppression de Customers du catalogue |
| `SeedCatalog` | TP3 : genres (Guid) depuis JSON + films |

Commandes utilisées : `dotnet ef migrations add <Nom>` puis `dotnet ef database update`. Avec deux contextes, on ajoute `--context ...` (voir TP3).

### 2.5 Contrôleurs et vues
- **MovieController** reçoit `ApplicationDbContext` par **injection dans le constructeur**. `Index` et `Details` lisent la base.
- **GenreController** : `Index` (`AsNoTracking().ToListAsync()`) et `Create` (GET/POST) avec des vues de type scaffolding (*List* et *Create*).

### 2.6 Relation Genre – Movie
`Genre.Movies` (collection) ↔ `Movie.GenreId` + `Movie.Genre` (navigation). Par convention, EF Core détecte une relation 1–N avec `GenreId` comme clé étrangère.

### 2.7 CRUD complet de Movie
| Action | Détail |
|---|---|
| Index | `Include(m => m.Genre)` pour afficher le **nom** du genre |
| Create | Liste déroulante des genres (`SelectList` + `asp-items`) |
| Edit (GET + POST) | Mise à jour (`[Bind("Id,Name,GenreId,IsAvailable")]`) |
| Delete | Page de confirmation (GET) puis `DeleteConfirmed` (POST, `[ActionName("Delete")]`) |

Les vues Create/Edit/Delete reprennent le **modèle de scaffolding** de Visual Studio.

### 2.8 Tri dynamique et pagination
`Index(string? sortOrder, int page = 1, int pageSize = 5)` :
- Liens de tri sur les colonnes **Nom** (`name_desc`) et **Genre** (`genre` / `genre_desc`).
- Pagination avec `Skip((page-1)*pageSize).Take(pageSize)` et des boutons **Précédent / Suivant**. Le tri est conservé d'une page à l'autre.
- Exemple : `/Movie?sortOrder=genre&page=2&pageSize=5`

### 2.9 Sécurité
- `[ValidateAntiForgeryToken]` protège contre le **CSRF**. Le jeton est ajouté automatiquement par `<form asp-action>`.
- Le **XSS** est évité par l'encodage HTML par défaut de Razor (`@...`).
- `[Bind]` limite les champs acceptés et protège contre le **sur-postage** (over-posting). Par exemple, `IsAvailable` ne peut pas être envoyé à la création.

### 2.10 Partie avancée 1 – Deuxième DbContext
```csharp
public class RentalDbContext : DbContext
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Rental> Rentals => Set<Rental>();
    protected override void OnModelCreating(ModelBuilder mb) => mb.HasDefaultSchema("rental");
}
```
- Il pointe vers **une autre base** (`DefaultConnection2` → `CinemaRentalDb`), dans le schéma `rental`.
- Chaque contexte a **son propre historique de migrations** (`__EFMigrationsHistory` dans chaque base) et son propre snapshot.
- `Rental.MovieId` est une **référence logique** : pas de clé étrangère ni de navigation, car `Movie` est dans une autre base.

### 2.11 Partie avancée 2 – Connexion MongoDB
Package `MongoDB.Driver`, section `"MongoDb"` dans `appsettings.json`, et dans `Program.cs` : `IMongoClient` (singleton) puis `IMongoDatabase`.

**Changements constatés par rapport à SQL Server / EF Core :**

| Aspect | SQL Server + EF Core | MongoDB |
|---|---|---|
| Schéma | Fixe (tables, colonnes, types), défini par les migrations | **Sans schéma imposé** : chaque document peut avoir des champs différents (tags, spoiler, langue…) |
| Données | Lignes dans des tables normalisées | Documents BSON (type JSON), imbriqués (`Tags` est un tableau dans le document) |
| Relations | Clés étrangères, `Include`, jointures | **Pas de jointures ni de FK** : référence logique (`MovieId`), dénormalisation |
| Transactions | ACID multi-tables (`SaveChanges` = 1 transaction) | Atomique **par document**. Transactions multi-documents seulement en replica set |
| Migrations | `dotnet ef migrations` / `database update` | **Aucun outil de migration** : la collection est créée au premier insert, les évolutions se gèrent dans le code |
| Accès | `DbContext`, `DbSet`, LINQ → SQL, suivi des modifications | `IMongoCollection<T>`, filtres/agrégations, **pas de change tracking** ni de `SaveChanges` |
| Outils | SSMS, explorateur de serveurs | MongoDB Compass, `mongosh` |

---

## 3. TP3 – Relations, Seed Data, DbContext

### 3.1 Finalisation des bases
**Customer passe dans le contexte de location** : il est retiré de `ApplicationDbContext`.
```powershell
dotnet ef migrations add CatalogV2 --context ApplicationDbContext --output-dir Migrations/Catalog
dotnet ef database update --context ApplicationDbContext
```
Avec deux contextes, `--context` est **obligatoire**. Sans lui, l'outil répond « More than one DbContext was found ».

Entités de location : `MembershipType (Id, Name, DiscountPercent)`, `Customer (Name, Email, MembershipTypeId, MembershipType, Rentals)` et `Rental (MovieId, CustomerId, Customer, RentedAt)`. Migration `AddMembershipType` (`--context RentalDbContext --output-dir Migrations/Rental`).

**Relations configurées avec l'API Fluent et choix du `DeleteBehavior` :**

| Relation | Contexte | DeleteBehavior | Justification |
|---|---|---|---|
| Genre 1–N Movie | Catalogue | **Restrict** | On ne supprime pas un genre qui contient encore des films (le défaut `Cascade` supprimerait les films) |
| MembershipType 1–N Customer | Location | **Restrict** | Un type d'abonnement utilisé par des clients ne doit pas disparaître |
| Customer 1–N Rental | Location | **Cascade** | Les locations d'un client supprimé n'ont plus de sens |

### 3.2 Clients : affichage
**Méthode 1 – `Include`** (`/Customer`) :
```csharp
var customers = await _db.Customers.AsNoTracking()
    .Include(c => c.MembershipType).OrderBy(c => c.Name).ToListAsync();
```
SQL généré (capturé avec `ToQueryString()`) :
```sql
SELECT [c].[Id], [c].[Email], [c].[MembershipTypeId], [c].[Name], [m].[Id], [m].[DiscountPercent], [m].[Name]
FROM [rental].[Customers] AS [c]
INNER JOIN [rental].[MembershipTypes] AS [m] ON [c].[MembershipTypeId] = [m].[Id]
ORDER BY [c].[Name]
```
**Méthode 2 – `Select` vers un ViewModel** (`/Customer/IndexProjection`) :
```csharp
_db.Customers.OrderBy(c => c.Name).Select(c => new CustomerListItemViewModel {
    Name = c.Name, Email = c.Email,
    MembershipName = c.MembershipType!.Name, DiscountPercent = c.MembershipType.DiscountPercent })
```
```sql
SELECT [c].[Name], [c].[Email], [m].[Name] AS [MembershipName], [m].[DiscountPercent]
FROM [rental].[Customers] AS [c]
INNER JOIN [rental].[MembershipTypes] AS [m] ON [c].[MembershipTypeId] = [m].[Id]
ORDER BY [c].[Name]
```
Le SQL est aussi affiché dans la console grâce à `LogTo(Console.WriteLine, ...)` sur `RentalDbContext`.

**Ce qu'on remarque :**
- Les deux requêtes font **une seule jointure** (`INNER JOIN`, car la FK est obligatoire). Il n'y a pas de problème N+1.
- `Include` charge **toutes les colonnes** des deux tables (7 colonnes, dont `Id` et `MembershipTypeId` inutiles pour l'affichage) et crée des entités complètes.
- `Select` ne charge **que les 4 colonnes utiles** : moins de données transférées, et des objets plus légers.
- Avec une projection, EF **ne suit pas** les objets retournés (ce ne sont pas des entités), donc `AsNoTracking()` est inutile.

**Effet de `AsNoTracking()`** : EF Core ne met pas les entités dans le **Change Tracker**. Il n'y a ni copie des valeurs d'origine ni détection des changements, donc c'est **plus rapide et moins gourmand en mémoire**, idéal en **lecture seule**. En contrepartie, une modification de ces objets ne sera **pas** sauvegardée par `SaveChanges()`. Le SQL envoyé est **identique** : la différence est uniquement côté application.

### 3.3 Ajout d'un client et ModelState
`/Customer/Create` : champs Nom, Email, et liste déroulante **Type d'abonnement** (`ViewBag.Memberships`, chargée par `LoadMemberships()`).

Dans la branche `!ModelState.IsValid` :
```csharp
ViewBag.Errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
```
**Ce que cela produit :** `ModelState` contient une entrée par champ posté, chacune avec sa liste d'erreurs. `SelectMany` **aplatit** toutes ces listes en une seule, puis `Select` garde le texte. La vue affiche donc, en rouge au-dessus du formulaire, **la liste complète de toutes les erreurs** :
- erreurs de **validation** : `[Required]` (« The Name field is required. »), `[StringLength(100)]`, `[EmailAddress]` (« The Email field is not a valid e-mail address. ») ;
- erreurs de **liaison** (model binding) : une valeur impossible à convertir, par exemple du texte dans `MembershipTypeId` (« The value 'abc' is not valid for MembershipTypeId. »).

C'est un **résumé global**, équivalent à `<div asp-validation-summary="All">`, alors que les `<span asp-validation-for>` affichent l'erreur sous chaque champ.

> Pour voir ce résumé, il faut que la requête arrive au serveur. La validation **côté client** (jQuery Validation) bloque d'abord les erreurs simples. Pour tester : désactiver JavaScript, ou saisir une valeur que seul le serveur rejette.

### 3.4 Seed Data
**Règles de `HasData` :**
- Les clés primaires doivent être **explicites** (même pour un `int` auto-incrémenté). C'est avec la clé qu'EF sait quelle ligne mettre à jour ou supprimer à la migration suivante.
- Les données sont **figées dans la migration** : si on modifie le seed, `migrations add` génère un `UPDATE` ou un `DELETE`.
- On ne renseigne que les **clés étrangères** (`GenreId`), jamais les navigations (`Genre`, `Movies`).
- Les identifiants doivent être **stables** : un `Guid.NewGuid()` changerait à chaque exécution.
- **Chaque DbContext seed ses propres tables.**

**Catalogue** : `Data/Seed/genres.json` (genres avec Guid), copié dans `bin/` grâce à `<CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>` dans le `.csproj`, puis lu dans `OnModelCreating` avec `JsonSerializer`. Films seedés : Inception, Gladiator, Interstellar.

**Location** : MembershipType (Standard 0 %, Premium 10 %, Gold 20 %) et clients (Amal Ben Salah, Youssef Trabelsi).

```powershell
dotnet ef migrations add SeedCatalog --context ApplicationDbContext --output-dir Migrations/Catalog
dotnet ef migrations add SeedRental  --context RentalDbContext      --output-dir Migrations/Rental
dotnet ef database update --context ApplicationDbContext
dotnet ef database update --context RentalDbContext
```

**Remarques / corrections apportées à l'énoncé :**
1. `var Science-fiction = ...` n'est pas un identifiant C# valide (le `-` est l'opérateur moins). La variable s'appelle `scienceFiction`.
2. `Genre.Id` passe de `int` (TP2) à **`Guid`** (TP3), et `Movie.GenreId` aussi. EF génère un `ALTER COLUMN int IDENTITY → uniqueidentifier`, que **SQL Server refuse**. La migration `SeedCatalog` a donc été **corrigée à la main** : elle supprime puis recrée les tables `Genres` et `Movies`, puis insère le seed. ⚠️ Les films créés à la main pendant le TP2 sont perdus à cette étape.

### 3.5 Gestion d'un film
**Ajout (`MovieController.Create`)** :
- Liste déroulante des genres depuis `ApplicationDbContext`.
- Validation avec messages en français :
  ```csharp
  [Required(ErrorMessage = "Le nom du film est obligatoire.")]
  [StringLength(100, MinimumLength = 2, ErrorMessage = "Le nom doit contenir entre 2 et 100 caractères.")]
  public string Name { get; set; }
  ```
- `IsAvailable` est mis à `true` par le serveur et absent du `[Bind("Name,GenreId")]`, donc impossible à saisir.
- `[ValidateAntiForgeryToken]`, puis redirection vers `Index` en cas de succès.
- La liste des films affiche le **nom** du genre (`Include`), pas son Guid.

**Location d'un film (opération sur deux bases) – `Services/RentalService.cs`**

Étapes de `RentAsync(movieId, customerId)` :
1. Vérifie que le client existe (base location) et que le film existe et est disponible (catalogue).
2. **Base catalogue** : `IsAvailable = false`, puis `SaveChanges()`.
3. **Base location** : ajoute une ligne `Rental`, puis `SaveChanges()`.

**Pourquoi ce n'est plus atomique ?** Ce sont **deux bases différentes**, donc deux `SaveChanges` et **deux transactions indépendantes**. Si l'étape 3 échoue après l'étape 2, le film est marqué loué alors qu'aucune location n'existe. Une transaction unique couvrant les deux bases (transaction distribuée) n'est pas proposée par EF Core.

**Comment on la sécurise :**
- **Concurrence optimiste** : `IsAvailable` est déclaré jeton de concurrence (`.IsConcurrencyToken()`). EF génère `UPDATE Movies SET IsAvailable = 0 WHERE Id = @id AND IsAvailable = 1`. Si deux clients louent le même film en même temps, le second `UPDATE` touche 0 ligne et lève une `DbUpdateConcurrencyException`. Le service renvoie alors « Ce film vient d'être loué par un autre client. »
- **Compensation** : si l'insertion de `Rental` échoue, on **annule l'étape 2** (`IsAvailable = true`, puis `SaveChanges`) et on renvoie un message d'erreur. Si la compensation échoue elle aussi, l'incident est journalisé (`LogCritical`).

**Action `Rent`** : `[HttpPost]` + `[ValidateAntiForgeryToken]`. Elle appelle le service, puis passe le message de succès ou d'erreur par `TempData` à la vue Details. Le bouton **« Louer »** (avec le choix du client) n'est affiché que si `IsAvailable` est vrai.

### 3.6 MongoDB : avis des clients
Document `Review` : `MovieId`, `CustomerName`, `Rating` (1–5), `Comment`, et des champs **facultatifs** (`Tags`, `Spoiler`, `Language`), absents du document s'ils sont vides (`[BsonIgnoreIfNull]`). C'est la **structure variable** décrite dans le TP.

`Services/ReviewService.cs` :

| Besoin | Implémentation |
|---|---|
| Avis d'un film | `Find(r => r.MovieId == movieId).SortByDescending(r => r.CreatedAt)` |
| Insérer un avis | `InsertOneAsync(review)` |
| Note moyenne | Agrégation `$match` puis `$group` avec `$avg` : `Aggregate().Match(...).Group(r => r.MovieId, g => new { Average = g.Average(r => r.Rating) })` |

**`MovieController.Details`** :
1. charge le film et son genre depuis **SQL Server** ;
2. charge les avis et la note moyenne depuis **MongoDB** ;
3. transmet le tout à la vue avec **`MovieDetailsViewModel`** (Movie, Reviews, AverageRating, liste des clients pour « Louer », formulaire NewReview).

La vue affiche la note moyenne, la liste des avis, et le formulaire **« Donner un avis »** (POST `AddReview`, protégé par jeton anti-falsification et validé par `ReviewInputViewModel`). Si MongoDB ne répond pas (délai de 3 s), la page reste utilisable et affiche « Les avis sont indisponibles ».

---

## 4. URL de test

| URL | TP | Attendu |
|---|---|---|
| `/Movie` ou `/Movie/Index` | 1/2 | Liste des films (tri, pagination) |
| `/Movie/Details/1` | 1/3 | Détails + Louer + avis MongoDB |
| `/Movie/Edit/1` | 2 | Formulaire d'édition (TP1 : `Test Id1`) |
| `/Movie/released/2020/03` | 1 | `Films sortis en 03/2020` |
| `/Movie/released/2020` | 1 | `Films sortis en 2020 (tous les mois)` |
| `/Movie/released/20/03`, `/Movie/released/2020/13` | 1 | 404 (contraintes) |
| `/Movie/MovieCustomers/1` | 1 | Film + clients (ViewModel) |
| `/Movie/CustomerDetails/2` / `99` | 1 | `Youssef` / `Client introuvable` |
| `/Movie/Create` | 2/3 | Ajout d'un film |
| `/Movie?sortOrder=genre&page=1&pageSize=2` | 2 | Tri par genre, 2 par page |
| `/Genre`, `/Genre/Create` | 2 | Liste et ajout de genres |
| `/Customer` | 3 | Clients (Include) |
| `/Customer/IndexProjection` | 3 | Clients (Select → ViewModel) |
| `/Customer/Create` | 3 | Ajout d'un client + erreurs ModelState |
