# Models

Mock data (`wwwroot/js/data/products.js`) aşağıdakı modelə uyğundur. ASP.NET Core JSON-u standart olaraq camelCase qaytardığı üçün adlar JavaScript-də `id`, `oldPrice`, `isNew` kimidir.

| Product | Tip | Qeyd |
| --- | --- | --- |
| Id | int | |
| Name | string | |
| Category | string | `t-shirts`, `shirts`, `trousers`, `jeans`, `jackets`, `hoodies`, `dresses`, `tops` |
| Gender | string | `men`, `women` |
| Price | decimal | AZN |
| OldPrice | decimal? | Doludursa, məhsul endirimdədir |
| Description | string | |
| Images | List\<string\> | Birinci şəkil kartda, ikinci üzərinə gələndə görünür |
| AvailableSizes | List\<string\> | |
| AvailableColors | List\<string\> | Rəng açarı, adı və kodu `config.js`-dədir |
| IsNew | bool | "Yeni gələnlər" |
| IsFeatured | bool | "Ən çox satılanlar" və ana səhifə bölmələri |

**CartItem:** ProductId, Size, Color, Quantity.

**CheckoutVM:** FirstName, LastName, PhoneNumber, City, PostalCode, Address, Note, DeliveryMethod, PaymentMethod.
