# FashionStore

Kişi və qadın geyimləri mağazası: ASP.NET Core MVC 6, Entity Framework Core 6, PostgreSQL. Arxitektura, qaydalar və mərhələlər: [docs/PLAN.md](docs/PLAN.md).

> .NET 6-nın dəstəyi 12 noyabr 2024-də bitib, yeni təhlükəsizlik yeniləmələri çıxmır. Hədəf versiya bir yerdə, `Directory.Build.props` faylındadır.

## Tələblər

- .NET SDK 6.0.4xx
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

Production-da `Site:BaseUrl` (məsələn, `https://magaza.az`) mütləqdir: şifrə bərpası linki yalnız bu ünvanla qurulur və sayt yalnız bu domenə (www ilə və onsuz) cavab verir. Başqa domenlər də lazımdırsa, hamısını `AllowedHosts` ilə yazın: `magaza.az;www.magaza.az;magaza.com`.

Məktublar bazadakı növbədən göndərilir və Data Protection açarı ilə şifrələnir. Serverdə bu açarlar qalıcı qovluqda olmalıdır (konteynerdə volume), əks halda yenidən yerləşdirəndə növbədəki məktublar açılmır və istifadəçilər hesabdan çıxır.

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
