# Arxitektura və implementasiya planı

## Qərarlar

| Mövzu | Qərar |
| --- | --- |
| Platforma | .NET 10 (LTS), ASP.NET Core MVC 10, EF Core 10, Npgsql 10 |
| Çatdırılma | `DeliveryMethods` və `DeliveryCities` cədvəlləri: Bakı 5 AZN, regionlar 7 AZN, 100 AZN-dən pulsuz. Admin paneldən dəyişir |
| E-poçt | SMTP: sifariş təsdiqi və şifrə bərpası. Checkout-da sahə məcburi deyil |
| URL | Azərbaycan dilində: `/magaza`, `/mehsul/{slug}`, `/sebet`, `/sifaris` |
| Repository qatı | Yoxdur. `DbContext` bu işi görür, biznes məntiqi servislərdədir |
| Səbət və istək siyahısı | Bazada. Qonaq cookie-dəki təsadüfi tokenlə tanınır, bazada yalnız hash saxlanır |
| Şəkillər | `IImageStorage`: Cloudinary, development-də lokal qovluq |

## Sifariş statusları

Əsas ardıcıllıq: Pending → Confirmed → Processing → Shipped → Delivered.

| Əməliyyat | Qayda | Səbəb | Stok | Ödəniş |
| --- | --- | --- | --- | --- |
| İrəli keçid | Yalnız növbəti statusa | İstəyə bağlı | Dəyişmir | Delivered olanda Paid |
| Düzəliş (geri) | Aktiv sifariş əvvəlki istənilən statusa | Məcburi | Dəyişmir, mal onsuz da çıxılıb | Delivered-dən geri qayıdanda Paid → Pending |
| Ləğv | Delivered-dən əvvəl | Admin üçün məcburi | Bir dəfə qaytarılır. Shipped-dən sonra yalnız admin malın geri gəldiyini təsdiqləyəndə | Pending qalır |
| Bərpa | Cancelled → Pending | Məcburi | Yenidən çıxılır, çatmırsa əməliyyat rədd olunur | Pending |

- Dəyişiklik bir servisdən keçir: status, ödəniş, stok və tarixçə eyni transaction-dadır.
- `Order.IsStockDeducted` stokun iki dəfə qaytarılmasının və ya çıxılmasının qarşısını alır.
- `OrderStatusHistory` əvvəlki və yeni statusu, ödənişi, stok təsirini, admini, tarixi və səbəbi saxlayır.
- Düzəliş, bərpa və Shipped-dən sonrakı ləğv `AuditLogs` cədvəlinə də ayrıca yazılır.
- Hər iki cədvəldə UPDATE, DELETE və TRUNCATE baza trigger-i ilə rədd edilir. Trigger-i yalnız cədvəlin sahibi söndürə bilər, ona görə production-da sayt migration-ı icra edən istifadəçidən fərqli, məhdud istifadəçi ilə qoşulmalıdır.
- Eyni sifarişi iki admin eyni anda dəyişsə, ikincisi xəta alır (`xmin`).

Sxem, trigger və məhdudiyyətlər hazırdır (mərhələ 4). Qaydalar `OrderStatusRules`-da, dəyişiklik `OrderStatusService`-dədir.

Göndəriləndən sonra ləğv olunmuş sifarişin malı anbara çatanda admin bunu sifariş səhifəsində təsdiqləyir: stok bir dəfə qaytarılır, tarixçəyə və `AuditLogs`-a yazılır.

## Checkout qaydaları

- Səbət və variantlar kilidlənir, qiymət, stok, çatdırılma haqqı və yekun bazadan hesablanır. Sifariş, stok, tarixçə və səbətin boşalması bir transaction-dadır.
- Alıcının gördüyü məbləğ dəyişibsə, sifariş yaranmır: yeni məbləğ göstərilir və təsdiq yenidən istənilir.
- Formanın təsadüfi tokeni həm təkrar göndərmənin qarşısını alır, həm də sifariş linkidir (`/sifaris/izle?token=`). Bazada yalnız hash var, sifariş nömrəsi giriş vermir. Link telefon və ünvanı göstərmir.
- Təsdiq məktubu yalnız e-poçt yazılanda göndərilir, linki `Site:BaseUrl`-dən qurulur.
- Hər yeni sifarişdə ayarlardakı əlaqə e-poçtuna bildiriş gedir. Ünvan boşdursa, bildiriş yoxdur və bu, loga yazılır.
- Status dəyişəndə müştəriyə məktub gedir (sifarişdə e-poçt varsa). Adminin yazdığı səbəb daxili qeyddir, məktuba düşmür. Qonağın izləmə linki yalnız təsdiq məktubundadır, çünki bazada onun yalnız hash-i var.

## Müştəri hesabı və rəylər

- Sifariş sorğusu həmişə `UserId` ilə süzülür: başqasının sifarişi 404 qaytarır. Müştəri düzəlişin səbəbini və adminin adını görmür.
- Qonaq sifarişi eyni e-poçtla açılmış hesaba avtomatik bağlanmır, çünki checkout-da yazılan e-poçt təsdiqlənmir.
- Şifrə dəyişmək üçün cari şifrə lazımdır, səhv cəhdlər girişdəki kimi sayılır. E-poçt ünvanı hesabdan dəyişdirilmir.
- Rəyi yalnız məhsulu hesabı ilə alıb təhvil götürmüş müştəri yazır, hər məhsula bir dəfə. Yeni və dəyişdirilmiş rəy admin təsdiqləyənə qədər görünmür. Saytda ad və soyadın ilk hərfi göstərilir.
- Müştəri mətni arada dəyişibsə, admin köhnə mətni təsdiqləyə bilmir.

## Kampaniyalar və bannerlər

- Satış qiyməti yalnız `Pricing.WithPrices`-də hesablanır: kart, məhsul səhifəsi, filtr, səbət və sifariş eyni qiyməti alır.
- Kampaniya endirimi məhsulun endirimsiz qiymətindən hesablanır. Endirimlər toplanmır: məhsulun öz endirimi və kampaniyalar arasından ən aşağı qiymət tətbiq olunur. Faiz ən çoxu 90-dır, qiyməti sıfıra salan endirim nəzərə alınmır.
- Sifariş alındığı andakı qiyməti saxlayır: kampaniyanın dəyişməsi və silinməsi köhnə sifarişə təsir etmir.
- Ana səhifənin hər yerində sırası ən kiçik olan aktiv banner görünür. Banner yoxdursa, hazır dizayn qalır. Hazır endirim bölməsi yalnız endirimli məhsul olanda görünür.
- Bannerin linki sayt daxilində (`/...`) və ya `https://` olmalıdır.

## Ayarlar və çatdırılma

- Ayarlar yaddaşda saxlanır və ən geci 30 saniyəyə yenilənir (bir neçə server olanda). Admin saxlayanda həmin serverdə dərhal dəyişir. Baza əlçatmazdırsa, standart dəyərlər işləyir.
- Valyuta yalnız yazılışdır, qiymətləri çevirmir. İlk sifarişdən sonra dəyişdirilmir.
- Yazı və fon rənglərinin kontrastı ən azı 4,5 olmalıdır.
- Bir şəhər yalnız bir çatdırılma üsuluna aiddir. Şəhəri olan ən azı bir aktiv üsul həmişə qalır.
- Dəyişikliklər `AuditLogs`-a yazılır.
- "Haqqımızda" səhifəsinin mətni və üç şəkli `/admin/haqqimizda` bölməsindən dəyişir. Admin saxlayana qədər və baza işləməyəndə dizaynın hazır məzmunu göstərilir.

## Admin paneldə müştərilər

- Admin hesabları siyahıda yoxdur və bu ekrandan dəyişdirilmir. E-poçt dəyişmir, çünki giriş və şifrə bərpası ona bağlıdır.
- Deaktiv etmək üçün səbəb məcburidir. Müştəri daxil ola bilmir, açıq sessiyası bir dəqiqəyə qədər bağlanır, sifarişləri və rəyləri qalır.
- `AuditLogs` müştərinin şəxsi məlumatını saxlamır.

## Mesajlar və abunəçilər

- Əlaqə formu `ContactMessages`-ə, xəbər bülleteni `NewsletterSubscribers`-ə yazılır. Admin `/admin/mesajlar` və `/admin/abuneciler` bölmələrində baxır, oxunmamış mesajların sayı menyudadır. Yeni mesaj ayarlardakı əlaqə e-poçtuna da göndərilir (saatda ən çoxu 20), "Cavabla" birbaşa müştəriyə gedir. Ünvan boşdursa, bildiriş yoxdur.
- Sayt bülleten göndərmir: siyahı CSV kimi yüklənir. Abunəlik məktubla təsdiqlənmir, ona görə göndərmə xidmətində təsdiq və abunəni dayandırma linki olmalıdır.
- Ünvanın artıq abunə olduğu bildirilmir. Eyni mesaj 10 dəqiqə ərzində təkrar yazılmır. Botlar üçün gizli sahə və IP limiti var.
- Silmə və CSV yükləmə `AuditLogs`-a şəxsi məlumatsız yazılır.

## Dashboard hesablamaları

- Dövr sifarişin verildiyi günə görədir (Bakı vaxtı), ən çoxu 366 gün.
- Gəlir təhvil verilmiş və ödənilmiş sifarişlərin yekun məbləğidir, çatdırılma haqqı daxildir. Geri qaytarılmış ödəniş sayılmır.
- "Ən çox satılanlar" ləğv edilməmiş bütün sifarişləri sayır.
- Yeni admin controller-ləri `AdminController`-dən törəməlidir. Test icazə yoxlamasını hamısı üçün tələb edir.

## Kataloq qaydaları

- Yeni və ya arxivdən qaytarılan məhsul gizli olur. Satışa çıxması üçün ən azı bir şəkil və bir aktiv variant lazımdır.
- Qiymət dəyişikliyi və kampaniyanın yaradılması, dəyişməsi, silinməsi `AuditLogs`-a yazılır.
- Sifarişi olan məhsul və variant silinmir: məhsul arxivlənir, variant satışdan çıxarılır. Tam silmə yalnız arxivdən olur və `AuditLogs`-a yazılır.
- Stok yalnız fərqlə dəyişir (artır/azalt), sətir kilidi altında. Hər dəyişiklik `StockMovements`-ə kim, nə vaxt və səbəblə yazılır.
- Eyni məhsulu iki admin eyni anda dəyişsə, ikincisi xəta alır (`xmin`).
- Şəkil: JPG, PNG, WebP, 5 MB-a qədər, növ faylın məzmunundan müəyyən olunur. Məhsula ən çoxu 12 şəkil.
- Kateqoriyalar ən çoxu iki səviyyəlidir.

## Hesab təhlükəsizliyi

- Hesab yalnız e-poçtdakı link açılıb qeydiyyat şifrəsi yazılandan sonra işləyir. Şifrə ona görə istənilir ki, başqasının ünvanı ilə qeydiyyatdan keçən şəxs ünvan sahibinin bir kliki ilə işlək hesab almasın.
- Qeydiyyat ünvanla hesabın olub-olmadığını bildirmir: cavab eynidir, hesab varsa sahibinə "hesabınız artıq var" məktubu gedir. Bir ünvana saatda ən çoxu 3 məktub (`RateLimit:RegistrationsPerHour`).
- Təsdiqlənməmiş hesabı yeni qeydiyyat əvəz edir, 7 gündən sonra isə silinir. Bərpa linki də ünvanı təsdiqləyir.
- Admin sessiyası brauzer bağlananda, 2 saat istifadə olunmayanda və istənilən halda 12 saatdan sonra bitir. Müştəri sessiyası 14 gündür.
- Giriş xətası səbəbi bildirmir. 5 səhv cəhddən sonra hesab 15 dəqiqə bağlanır, bir IP-dən dəqiqədə ən çoxu 10 form qəbul olunur.
- Şifrə dəyişəndə və ya hesab deaktiv olanda digər sessiyalar bir dəqiqəyə qədər bağlanır.
- Bərpa linki 2 saat etibarlıdır və bir dəfə işləyir. E-poçt ünvanı və link loga yazılmır.
- Proxy arxasında ziyarətçinin IP-si yalnız eyni serverdəki və `Proxy:Trusted` siyahısındakı proxy-dən qəbul olunur. Başqasının göndərdiyi `X-Forwarded-For` nəzərə alınmır.
- Şifrələr PBKDF2-SHA256, 600 000 iterasiya ilə saxlanır (OWASP). Köhnə hash növbəti girişdə yenilənir. Cavab müddəti hesabın olmadığını, bağlı və ya deaktiv olduğunu göstərmir.
- Bir hesaba saatda ən çoxu 3 bərpa məktubu gedir (`RateLimit:PasswordResetsPerHour`), hədd istifadəçiyə bildirilmir. Bir IP-dən saatda ən çoxu 20 sifariş qəbul olunur (`RateLimit:OrdersPerHour`).
- Production-da yalnız `Site:BaseUrl` domeni (www ilə və onsuz) cavab alır. Əlavə domenlər `AllowedHosts` ilə verilir.
- `SecurityTests` bütün admin ünvanlarını və POST sorğularını routing-dən götürüb yoxlayır: yeni səhifə icazəsiz və ya CSRF-siz qala bilməz.
- Səbət və istək siyahısı üçün ayrıca limit var: bir IP-dən dəqiqədə 120 dəyişiklik (`RateLimit:CartChangesPerMinute`). Axtarış və ölçü, rəng, qiymət filterləri üçün də: dəqiqədə 120 (`RateLimit:SearchesPerMinute`). IPv6-da limit /64 şəbəkəyə görədir.
- Brauzerdəki sorğular 15 saniyədən sonra dayandırılır, düymələr bağlı qalmır. Limit keçiləndə mesaj "bir dəqiqə gözləyin" deyir.

## Məktub növbəsi

- Məktub `OutgoingEmails` cədvəlinə sifarişlə, mesajla və ya bərpa sorğusu ilə birlikdə yazılır, göndəriləndən sonra silinir. Sayt dayansa da itmir.
- Məzmun Data Protection ilə şifrələnir, çünki içində gizli linklər var. Açar dəyişsə, növbədəki məktub açılmır və bu, loga yazılır.
- Göndərilməyən məktub 7 dəfə sınanır (5 san, 30 san, 5 dəq, 30 dəq, 2 saat, 6 saat fasilə ilə), sonra silinir və `error-*.log`-a yazılır.
- Server məhz göndərmə anında sönsə, məktub 5 dəqiqə sonra yenidən göndərilir, ona görə nadir halda iki dəfə gedə bilər.

## Loglama və xətalar

- Hər sorğu bir sətirdir: metod, yol, status, müddət. Sorğu parametrləri, forma məlumatı, e-poçt, telefon, şifrə və token loga yazılmır. Uğursuz giriş yalnız `UserId` ilə qeyd olunur.
- Xəta səhifəsindəki "Sorğu kodu" logdakı `RequestId` ilə eynidir.
- `error-*.log` yalnız əsl nasazlıqlar üçündür. Ziyarətçinin yarımçıq qoyduğu sorğu 499, pozuq sorğu 400 sayılır və ora düşmür. `/xeta/...` ünvanını əl ilə açmaq da xəta yaratmır.
- Baza işləməyəndə daxil olmuş istifadəçi də xəta səhifəsini görür, sessiyası itmir. Bazasız səhifələr (əlaqə, haqqımızda) açılır.
- Bazaya çatmaq olmayanda növbəti 3 saniyədəki sorğular gözləmir. Qoşulma həddi 5 saniyədir (bağlantıda `Timeout` yazılmayıbsa).
- 51 MB-dan böyük yükləmədə admin bağlantı xətası yox, 413 səhifəsi görür (300 MB-a qədər).
- Production-da çatışmayan ayar (baza, `Site:BaseUrl`, SMTP, Cloudinary) sayt açılanda loga xəbərdarlıq kimi yazılır, dəyəri yazılmır.
- Log testləri paralel getmir: Serilog-un loggeri proses üzrə birdir.

## SEO və sürət

- İndekslənən səhifələr: ana səhifə, mağazanın bölmələri, tək kateqoriya, yenilər, endirim, məhsul, haqqımızda, əlaqə. Yalnız onlar `ViewData["Canonical"]` verir, qalan hər səhifə `noindex` olur. Sıralama canonical ünvandan çıxır.
- Tam ünvanlar `Site:BaseUrl`-dən qurulur, `Host` başlığından yox.
- Struktur məlumat: mağaza, məhsul (qiymət, stok, reytinq) və yol. Mətn JSON-da `\u003C` kimi kodlaşdırılır, məhsulun adı skriptə çevrilə bilmir. Rəy yoxdursa, reytinq yazılmır.
- Versiyalı (`?v=`) css və js bir il, qalan statik fayllar bir gün saxlanır. HTML keşlənmir.
- Cavablar sıxılır (br, gzip). `/admin`, `/hesab` və `/sifaris` istisnadır: sıxılmış şəxsi səhifənin ölçüsündən məzmunu tapmağa çalışan hücumlar var.
- HEAD sorğusu GET kimi işlənir, cavabın gövdəsi göndərilmir.

## Demo məlumat

- Demo sətirlər `SeedKey` ilə tanınır. Admin panel bu sahəni doldurmur.
- Seed yalnız çatışmayanı yaradır, təmizləmə yalnız `SeedKey`-i dolu olanı silir. Hər biri ayrı əmr və ayrı transaction-dır.
- Admin eyni adlı kateqoriya, rəng və ya ölçü yaradıbsa, seed onu dəyişmədən istifadə edir.
- Adminin sildiyi demo məhsul növbəti `seed-demo` ilə geri qayıdır.

## Mərhələlər

| # | Mərhələ | Vəziyyət |
| --- | --- | --- |
| 1 | Frontend auditi | Hazır |
| 2 | MVC karkası, Serilog, 404/500, təhlükəsizlik başlıqları | Hazır |
| 3 | PostgreSQL və EF Core | Hazır |
| 4 | Entity, əlaqələr, audit qorunması, demo seed | Hazır |
| 5 | Identity, rollar, ilk admin, SMTP və şifrə bərpası | Hazır |
| 6 | Admin panel karkası və dashboard | Hazır |
| 7 | Məhsul, kateqoriya, rəng, ölçü və stok idarəetməsi, şəkil servisi | Hazır |
| 8 | Mağaza və məhsul səhifələri serverdən. `products.js` silinir | Hazır |
| 9 | Səbət və istək siyahısı | Hazır |
| 10 | Checkout, sifarişlər, status servisi və admin ekranı, təsdiq e-poçtu | Hazır |
| 11 | Müştəri hesabı, rəylər | Hazır |
| 12 | Bannerlər, kampaniyalar, ayarlar, admin paneldə müştərilər | Hazır |
| 13 | Loglama və xəta emalının yekun yoxlaması | Hazır |
| 14 | Test və təhlükəsizlik auditi | Hazır |
| 15 | SEO, performans, README | Hazır |
| 16 | .NET 6-dan .NET 10-a keçid | Hazır |

Gəlir yalnız Delivered sifarişlərdən hesablanır.
