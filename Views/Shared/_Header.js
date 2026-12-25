/* PARTIAL: _Header. Razor-a keçid: ilk iki və son sətri silib faylı _Header.cshtml adlandırın. */
document.currentScript.insertAdjacentHTML('beforebegin', `
<a class="skip-link" href="#main">Əsas məzmuna keç</a>
<header class="site-header" id="siteHeader">
  <div class="site-header__inner">
    <button class="icon-btn site-header__burger" type="button" data-open-dialog="mobileMenu" aria-label="Menyunu aç">
      <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 8h18M3 16h18"/></svg>
    </button>

    <nav class="main-nav" aria-label="Əsas menyu">
      <ul class="main-nav__list">
        <li class="main-nav__item">
          <a href="../Shop/Index.html?gender=women">Qadın</a>
          <div class="mega">
            <ul>
              <li><a href="../Shop/Index.html?gender=women">Hamısına bax</a></li>
              <li><a href="../Shop/Index.html?gender=women&amp;category=dresses">Donlar</a></li>
              <li><a href="../Shop/Index.html?gender=women&amp;category=tops">Toplar və trikotaj</a></li>
              <li><a href="../Shop/Index.html?gender=women&amp;category=shirts">Köynəklər</a></li>
              <li><a href="../Shop/Index.html?gender=women&amp;category=trousers">Şalvarlar</a></li>
              <li><a href="../Shop/Index.html?gender=women&amp;category=jeans">Cinslər</a></li>
              <li><a href="../Shop/Index.html?gender=women&amp;category=jackets">Gödəkçə və paltolar</a></li>
            </ul>
          </div>
        </li>
        <li class="main-nav__item">
          <a href="../Shop/Index.html?gender=men">Kişi</a>
          <div class="mega">
            <ul>
              <li><a href="../Shop/Index.html?gender=men">Hamısına bax</a></li>
              <li><a href="../Shop/Index.html?gender=men&amp;category=t-shirts">T-shirtlər</a></li>
              <li><a href="../Shop/Index.html?gender=men&amp;category=shirts">Köynəklər</a></li>
              <li><a href="../Shop/Index.html?gender=men&amp;category=trousers">Şalvarlar</a></li>
              <li><a href="../Shop/Index.html?gender=men&amp;category=jeans">Cinslər</a></li>
              <li><a href="../Shop/Index.html?gender=men&amp;category=jackets">Gödəkçə və paltolar</a></li>
              <li><a href="../Shop/Index.html?gender=men&amp;category=hoodies">Hudilər</a></li>
            </ul>
          </div>
        </li>
        <li class="main-nav__item"><a href="../Shop/Index.html?new=true">Yenilər</a></li>
        <li class="main-nav__item"><a href="../Shop/Index.html?sale=true">Endirim</a></li>
      </ul>
    </nav>

    <a class="logo" href="../Home/Index.html" aria-label="NARIN, ana səhifə">NARIN</a>

    <div class="site-header__tools">
      <button class="icon-btn" type="button" data-open-dialog="searchDialog" aria-label="Axtarış">
        <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="m16 16 5 5"/></svg>
      </button>
      <a class="icon-btn site-header__account" href="../Account/Login.html" aria-label="Hesab">
        <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="8" r="4"/><path d="M4 21c0-4.5 3.5-7 8-7s8 2.5 8 7"/></svg>
      </a>
      <a class="icon-btn" href="../Account/Wishlist.html" aria-label="İstək siyahısı">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 20.5S3.5 15.5 3.5 9.3A4.7 4.7 0 0 1 12 6.7a4.7 4.7 0 0 1 8.5 2.6c0 6.2-8.5 11.2-8.5 11.2z"/></svg>
        <span class="icon-btn__count" data-wishlist-count hidden></span>
      </a>
      <a class="icon-btn" href="../Cart/Index.html" aria-label="Səbət">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4.5 8h15l1 13h-17zM8.5 8V6.5a3.5 3.5 0 0 1 7 0V8"/></svg>
        <span class="icon-btn__count" data-cart-count hidden></span>
      </a>
    </div>
  </div>
</header>

<dialog class="drawer" id="mobileMenu" aria-label="Menyu">
  <div class="drawer__head">
    <span class="logo">NARIN</span>
    <button class="icon-btn" type="button" data-close-dialog aria-label="Menyunu bağla">
      <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 5 14 14M19 5 5 19"/></svg>
    </button>
  </div>
  <nav class="mobile-nav" aria-label="Mobil menyu">
    <details>
      <summary>Qadın</summary>
      <a href="../Shop/Index.html?gender=women">Hamısına bax</a>
      <a href="../Shop/Index.html?gender=women&amp;category=dresses">Donlar</a>
      <a href="../Shop/Index.html?gender=women&amp;category=tops">Toplar və trikotaj</a>
      <a href="../Shop/Index.html?gender=women&amp;category=shirts">Köynəklər</a>
      <a href="../Shop/Index.html?gender=women&amp;category=trousers">Şalvarlar</a>
      <a href="../Shop/Index.html?gender=women&amp;category=jeans">Cinslər</a>
      <a href="../Shop/Index.html?gender=women&amp;category=jackets">Gödəkçə və paltolar</a>
    </details>
    <details>
      <summary>Kişi</summary>
      <a href="../Shop/Index.html?gender=men">Hamısına bax</a>
      <a href="../Shop/Index.html?gender=men&amp;category=t-shirts">T-shirtlər</a>
      <a href="../Shop/Index.html?gender=men&amp;category=shirts">Köynəklər</a>
      <a href="../Shop/Index.html?gender=men&amp;category=trousers">Şalvarlar</a>
      <a href="../Shop/Index.html?gender=men&amp;category=jeans">Cinslər</a>
      <a href="../Shop/Index.html?gender=men&amp;category=jackets">Gödəkçə və paltolar</a>
      <a href="../Shop/Index.html?gender=men&amp;category=hoodies">Hudilər</a>
    </details>
    <a class="mobile-nav__top" href="../Shop/Index.html?new=true">Yenilər</a>
    <a class="mobile-nav__top" href="../Shop/Index.html?sale=true">Endirim</a>
    <div class="mobile-nav__minor">
      <a href="../Account/Login.html">Daxil ol və ya qeydiyyatdan keç</a>
      <a href="../Account/Wishlist.html">İstək siyahısı</a>
      <a href="../Home/About.html">Haqqımızda</a>
      <a href="../Home/Contact.html">Əlaqə</a>
    </div>
  </nav>
</dialog>

<dialog class="search-dialog" id="searchDialog" aria-label="Məhsul axtarışı">
  <form class="search-dialog__form" action="../Shop/Index.html" method="get" role="search">
    <input type="search" name="q" placeholder="Nə axtarırsınız?" aria-label="Məhsul axtarışı" autocomplete="off" required>
    <button class="link-btn" type="submit">Axtar</button>
    <button class="icon-btn" type="button" data-close-dialog aria-label="Axtarışı bağla">
      <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m5 5 14 14M19 5 5 19"/></svg>
    </button>
  </form>
  <div class="search-dialog__results" id="searchResults" aria-live="polite"></div>
</dialog>
`);
