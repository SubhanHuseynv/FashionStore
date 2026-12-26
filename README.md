# FashionStore

Kişi və qadın geyimləri mağazası: ASP.NET Core MVC 10, Entity Framework Core 10, PostgreSQL. Arxitektura, qaydalar və mərhələlər: [docs/PLAN.md](docs/PLAN.md).

> .NET 10 uzunmüddətli dəstək (LTS) versiyasıdır, təhlükəsizlik yeniləmələri noyabr 2028-ə qədər çıxır. Hədəf versiya bir yerdə, `Directory.Build.props` faylındadır.

## Tələblər

- .NET SDK 10.0.4xx
- Visual Studio 2026 (18.0 və yuxarı), VS Code və ya yalnız terminal. Visual Studio 2022 .NET 10 layihəsini qurmur
- PostgreSQL (lokal kompüterdə port 5433)

## Quraşdırma

Əmrlər layihənin kök qovluğundan işlədilir.

### Baza

Bağlantı source code-da saxlanmır. Lokal kompüterdə User Secrets istifadə olunur:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5433;Database=fashionstore;Username=postgres;Password=SIFRENIZ" --project src/FashionStore
```

Production-da eyni dəyər `ConnectionStrings__DefaultConnection` environment variable-dır.

```powershell
dotnet tool restore
dotnet ef database update --project src/FashionStore
dotnet run --project src/FashionStore -- seed-base
```

`database update` bazanı yaradır və migration-ları tətbiq edir. İstifadəçinin baza yaratmaq hüququ yoxdursa, əvvəlcə `CREATE DATABASE fashionstore;` icra edin.

Yeni migration: `dotnet ef migrations add Ad --project src/FashionStore -o Data/Migrations`

### İlk admin

```powershell
dotnet user-secrets set "Admin:Email" "admin@example.az" --project src/FashionStore
dotnet user-secrets set "Admin:Password" "EN_AZI_12_SIMVOL" --project src/FashionStore
dotnet run --project src/FashionStore -- create-admin
```

Əmr təkrar icra olunanda mövcud admini dəyişmir. Bu e-poçtla müştəri hesabı varsa, ona admin hüququ vermir. Hesab yarandıqdan sonra şifrəni silin: `dotnet user-secrets remove "Admin:Password" --project src/FashionStore`

Admin paneli `/admin` ünvanındadır. Admin hesabı ilə giriş etdikdən sonra "Hesabım" səhifəsində də linki görünür.

### E-poçt

Development-də SMTP təyin edilməyibsə, məktublar `src/FashionStore/mail/` qovluğuna `.eml` faylı kimi yazılır. Real göndərmə üçün `Smtp:Host`, `Smtp:Port` (587 və ya 465), `Smtp:UserName`, `Smtp:Password`, `Smtp:FromAddress` dəyərlərini User Secrets və ya environment variable ilə verin. `Smtp:FromName` boşdursa, göndərən kimi admin paneldəki mağaza adı yazılır.

Mağazanın adı, loqosu, rəngləri, əlaqə məlumatları və çatdırılma şərtləri admin paneldə dəyişir: `/admin/ayarlar`, `/admin/catdirilma`.

Ayarlardakı əlaqə e-poçtunu mütləq yazın: yeni sifarişlər və əlaqə formundan mesajlar bu ünvana göndərilir. Müştəri sifariş təsdiqini və hər status dəyişikliyini məktubla alır (e-poçt yazıbsa).

Production-da `Site:BaseUrl` (məsələn, `https://magaza.az`) mütləqdir: qeydiyyatın təsdiqi və şifrə bərpası linkləri yalnız bu ünvanla qurulur və sayt yalnız bu domenə (www ilə və onsuz) cavab verir. Başqa domenlər də lazımdırsa, hamısını `AllowedHosts` ilə yazın: `magaza.az;www.magaza.az;magaza.com`.

Məktublar bazadakı növbədən göndərilir və Data Protection açarı ilə şifrələnir. Serverdə bu açarlar qalıcı qovluqda olmalıdır (konteynerdə volume, `DataProtection__KeysPath`), əks halda yenidən yerləşdirəndə növbədəki məktublar açılmır və istifadəçilər hesabdan çıxır.

### Proxy (nginx, CDN)

Proxy eyni serverdədirsə, ayar lazım deyil. Başqa ünvandadırsa, onu `Proxy__Trusted` environment variable ilə verin: `10.0.0.5, 172.16.0.0/12`. Proxy `X-Forwarded-For` və `X-Forwarded-Proto` başlıqlarını göndərməlidir.

### Şəkillər

Development-də Cloudinary təyin edilməyibsə, şəkillər `src/FashionStore/wwwroot/uploads/` qovluğunda saxlanır (git-ə düşmür). Production-da Cloudinary mütləqdir:

```powershell
dotnet user-secrets set "Cloudinary:CloudName" "..." --project src/FashionStore
dotnet user-secrets set "Cloudinary:ApiKey" "..." --project src/FashionStore
dotnet user-secrets set "Cloudinary:ApiSecret" "..." --project src/FashionStore
```

Serverdə eyni dəyərlər `Cloudinary__CloudName`, `Cloudinary__ApiKey` və `Cloudinary__ApiSecret` environment variable-ları ilə verilir. Bir hesabda bir neçə mağaza varsa, `Cloudinary:Folder` hər biri üçün fərqli olmalıdır.

### İşə salmaq

```powershell
dotnet run --project src/FashionStore
```

Sayt: http://localhost:5180

## Məlumat əmrləri

| Əmr (`dotnet run --project src/FashionStore -- ...`) | Nə edir |
| --- | --- |
| `seed-base` | Mağaza ayarları, çatdırılma üsulları və şəhərlər. Cədvəl boş deyilsə, dəyişmir. |
| `create-admin` | İlk admin hesabını yaradır. |
| `seed-demo` | Çatışmayan demo məhsulları əlavə edir (cəmi 40). Mövcud məhsulları dəyişmir, dublikat yaratmır. |
| `clean-demo` | Yalnız demo məlumatını silir. Sifarişi olan demo məhsul silinmir, arxivlənir. |

## Yeni müştəri üçün mağaza

Kod dəyişmir: hər mağazanın öz bazası, environment variable-ları və açar qovluğu olur.

1. Aşağıdakı "Serverə yerləşdirmə" addımlarını yeni baza və domen ilə təkrarlayın.
2. `/admin/ayarlar`: ad, loqo, rənglər, valyuta, əlaqə məlumatları, SEO başlığı və təsviri. `/admin/catdirilma`: qiymətlər və şəhərlər.
3. Kateqoriya, məhsul və bannerləri admin paneldən əlavə edin. `seed-demo` yalnız təqdimat üçündür, sonra `clean-demo` ilə silinir.
4. `/admin/haqqimizda`: "Haqqımızda" səhifəsinin mətni və şəkilləri. Saxlayana qədər hazır mətn görünür.

## Serverə yerləşdirmə

Serverdə ASP.NET Core Runtime 6 və PostgreSQL lazımdır. Kompüterdə:

```powershell
dotnet test
dotnet publish src/FashionStore -c Release -o publish
dotnet ef migrations script --idempotent --project src/FashionStore -o publish/migrate.sql
```

`publish/wwwroot/uploads` serverə köçürülmür: orada yalnız Development-də yüklənmiş lokal şəkillər var.

Serverdə ardıcıllıq (hər yeniləmədə 1, 2, 3 və 5):

1. Bazanın ehtiyat nüsxəsi: `pg_dump -Fc fashionstore > fashionstore.dump`
2. Migration: `psql -v ON_ERROR_STOP=1 -d fashionstore -f migrate.sql`. Skript təkrar icra oluna bilir. `pg_trgm` genişlənməsini yaratmaq üçün istifadəçi bazanın sahibi olmalıdır.
3. Yeni faylları köçürün.
4. Yalnız ilk dəfə: `dotnet FashionStore.dll seed-base` və `dotnet FashionStore.dll create-admin`, sonra `Admin__Password` dəyərini silin.
5. Saytı işə salın: `dotnet FashionStore.dll --urls http://127.0.0.1:5000`. HTTPS-i qarşısındakı proxy (nginx və s.) verir. Proses systemd və ya Windows Service ilə daim işləməlidir.

### Environment variable-lar

| Ad | Məcburidir | Nə üçündür |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | bəli | `Production` |
| `ConnectionStrings__DefaultConnection` | bəli | PostgreSQL bağlantısı |
| `Site__BaseUrl` | bəli | `https://magaza.az`: linklər, canonical, sitemap və icazəli domen |
| `Smtp__Host`, `Smtp__Port`, `Smtp__UserName`, `Smtp__Password`, `Smtp__FromAddress` | bəli | Məktublar |
| `Cloudinary__CloudName`, `Cloudinary__ApiKey`, `Cloudinary__ApiSecret` | bəli | Şəkillər |
| `DataProtection__KeysPath` | konteynerdə | Açarların qalıcı qovluğu. Yalnız saytın istifadəçisi oxuya bilməlidir. İşləyən saytda dəyişəndə hamı hesabdan çıxır |
| `Cloudinary__Folder` | yox | Bir hesabda bir neçə mağaza varsa, hər birinə fərqli ad |
| `Smtp__FromName` | yox | Boşdursa, mağazanın adı |
| `AllowedHosts` | yox | Əlavə domenlər, `;` ilə |
| `Proxy__Trusted` | yox | Proxy başqa serverdədirsə, onun ünvanı |
| `RateLimit__SearchesPerMinute`, `RateLimit__RegistrationsPerHour` və s. | yox | Limitlər. Standart dəyərlər `docs/PLAN.md`-dədir |
| `Admin__Email`, `Admin__Password` | yalnız `create-admin` üçün | İlk admin |

Yerləşdirdikdən sonra yoxlayın: `/robots.txt` və `/sitemap.xml` sizin domeni göstərir, test sifarişinin məktubu gəlir, `logs/error-*.log` boşdur.

### Ehtiyat nüsxə

Hər gün `pg_dump` götürün və başqa serverdə saxlayın, açar qovluğunu da ora daxil edin. Bərpa: `pg_restore -d yeni_baza fashionstore.dump`. Bərpanı ən azı bir dəfə sınaqdan keçirin. Şəkillər Cloudinary-də qalır.

## SEO

`/sitemap.xml` və `/robots.txt` avtomatik yaranır, saytı Google Search Console-a əlavə edib sitemap ünvanını göstərmək kifayətdir. Development-də bütün sayt botlara bağlıdır. Səbət, hesab, axtarış nəticələri və çoxlu filter birləşmələri indekslənmir. Yeni açıq səhifə əlavə edəndə view-da `ViewData["Canonical"]` yazın, əks halda səhifə `noindex` olur.

## Layihənin quruluşu

| Qovluq (`src/FashionStore`) | Məzmun |
| --- | --- |
| `Areas/Admin` | Admin panel: controller, model və view-lar |
| `Controllers`, `Views`, `ViewComponents` | Mağazanın səhifələri |
| `Services` | Biznes qaydaları: kataloq, qiymət, səbət, sifariş, məktub, şəkil |
| `Data` | DbContext, cədvəl konfiqurasiyaları, migration-lar, seed |
| `Models`, `Validators` | Entity, view model, form yoxlamaları |
| `Middleware`, `Filters`, `Extensions` | Təhlükəsizlik başlıqları, xəta emalı, servis qeydiyyatı |

## Loglar

Loglar `src/FashionStore/logs/` qovluğundadır (git-ə düşmür): `app-*.log` bütün sorğular, `error-*.log` yalnız xətalar. Fayl hər gün və 50 MB-dan sonra yenilənir, son 30 `app` və 90 `error` faylı saxlanır. Yeri dəyişmək üçün `Serilog__WriteTo__1__Args__path` və `Serilog__WriteTo__2__Args__path` environment variable-larını verin.

Müştəri xəta səhifəsindəki "Sorğu kodu"nu desə, xətanı belə tapın:

```powershell
Select-String -Path src/FashionStore/logs/*.log -Pattern "SORĞU_KODU" -Context 0,15
```

## Testlər

```powershell
dotnet test
```

Baza testləri `FASHIONSTORE_TEST_DB` environment variable-ı olmadıqda buraxılır. Dəyər baza yarada bilən istifadəçinin bağlantısıdır. Hər test sinfi `fashionstore_test_...` adlı müvəqqəti baza yaradıb silir, mövcud bazalara toxunmur.
