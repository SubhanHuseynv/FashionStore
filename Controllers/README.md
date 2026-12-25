# Controllers

| Səhifə | Action |
| --- | --- |
| `Views/Home/Index.html`, `About.html`, `Contact.html` | `HomeController.Index`, `About`, `Contact` |
| `Views/Shop/Index.html` | `ShopController.Index(gender, category[], size[], color[], minPrice, maxPrice, new, sale, q, sort, page)` |
| `Views/Product/Details.html?id=1` | `ProductController.Details(int id)` |
| `Views/Cart/Index.html` | `CartController.Index` |
| `Views/Checkout/Index.html`, `Success.html` | `CheckoutController.Index` (GET, POST), `Success` |
| `Views/Account/Login.html`, `Wishlist.html` | `AccountController.Login`, `Register`, `Wishlist` |

Mağazanın URL parametrləri artıq bu adlarla işləyir, məsələn `?gender=women&category=jeans&page=2`.
