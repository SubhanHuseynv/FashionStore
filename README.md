# FashionStore (NARIN): frontend

Kişi və qadın geyimləri mağazasının statik frontend-i: HTML5, CSS3, Vanilla JavaScript. Bootstrap istifadə olunmayıb, çünki heç bir yerdə ehtiyac yaranmadı.

## Açmaq

`index.html` faylını brauzerdə açın (server tələb olunmur). Şəkillər Unsplash, şrift (Jost) Google Fonts üzərindən gəlir, ona görə internet lazımdır.

## Struktur

| Yol | Məzmun |
| --- | --- |
| `Views/<Controller>/<Action>.html` | Səhifələr |
| `Views/Shared/_*.js` | Ortaq hissələr: `_Header`, `_Footer`, `_Newsletter` |
| `wwwroot/css/base.css` | Rənglər, tipoqrafiya, boşluqlar (dizayn sistemi) |
| `wwwroot/css/layout.css`, `components.css`, `pages/` | Karkas, komponentlər, səhifə üslubları |
| `wwwroot/js/config.js` | Marşrutlar, kateqoriyalar, rənglər, şəhərlər, çatdırılma qiymətləri |
| `wwwroot/js/data/products.js` | 40 mock məhsul |
| `wwwroot/js/services/` | Məhsul sorğuları, səbət, istək siyahısı |
| `wwwroot/js/components/`, `pages/` | Kart, bildiriş, formalar; səhifə skriptləri |

## ASP.NET Core MVC-yə keçid

1. **Partial-lar.** `Views/Shared/_Header.js` adi HTML-dir: ilk iki və son sətri silib `_Header.cshtml` adlandırın. Digərləri də eyni qayda ilə.
2. **Layout.** İstənilən səhifənin `<main>` xaricindəki hissəsi `_Layout.cshtml` olur. Yerlər şərhlərlə işarələnib: `<partial name="_Header" />`, `@RenderBody()`, `@section Scripts`.
3. **View-lar.** Hər səhifənin `<main>` daxili uyğun `.cshtml` faylına köçür. `../Shop/Index.html` keçidləri `asp-controller="Shop" asp-action="Index"` olur.
4. **Marşrutlar.** JavaScript-dəki bütün ünvanlar `config.js` faylındakı `routes` obyektindədir.
5. **Məlumat.** `ProductService` metodları artıq `Promise` qaytarır, gövdələrini `fetch` ilə əvəz edin. Məhsul kartını serverdə çəkmək üçün `product-card.js` şablonu `_ProductCard.cshtml` olur.
6. **Formalar.** Sahə adları ViewModel property adlarıdır (`FirstName`, `PhoneNumber`, `City`), `data-error-for` isə `asp-validation-for` yerini tutur.

Modellər: [Models/README.md](Models/README.md). Action-lar: [Controllers/README.md](Controllers/README.md).

## Yayımdan əvvəl dəyişdirilməlidir

- Brend adı NARIN, telefon, e-poçt və ünvan nümunədir (`Views/Shared/`, `Views/Home/Contact.html`).
- Çatdırılma qiymətləri, 14 günlük qaytarma şərti və endirimlər nümunədir.
- Səbətin qiyməti backend-də yenidən hesablanmalıdır, brauzerdən gələn məbləğə etibar etməyin.
