/* PARTIAL: _Footer. Razor-a keçid: ilk iki və son sətri silib faylı _Footer.cshtml adlandırın. */
document.currentScript.insertAdjacentHTML('beforebegin', `
<footer class="site-footer">
  <div class="container site-footer__grid">
    <div class="site-footer__brand">
      <a class="logo" href="../Home/Index.html">NARIN</a>
      <p>Bakıda qurulmuş kişi və qadın geyimləri. Sadə biçim, təbii parça, uzun ömür.</p>
    </div>
    <nav aria-label="Alış-veriş">
      <h2>Alış-veriş</h2>
      <a href="../Shop/Index.html?gender=women">Qadın</a>
      <a href="../Shop/Index.html?gender=men">Kişi</a>
      <a href="../Shop/Index.html?new=true">Yenilər</a>
      <a href="../Shop/Index.html?sale=true">Endirim</a>
    </nav>
    <nav aria-label="Yardım">
      <h2>Yardım</h2>
      <a href="../Home/Contact.html#delivery">Çatdırılma</a>
      <a href="../Home/Contact.html#returns">Dəyişdirmə və qaytarma</a>
      <a href="../Home/Contact.html#payment">Ödəniş</a>
      <a href="../Home/Contact.html">Əlaqə</a>
    </nav>
    <nav aria-label="NARIN">
      <h2>NARIN</h2>
      <a href="../Home/About.html">Haqqımızda</a>
      <a href="../Account/Login.html">Hesab</a>
      <a href="../Account/Wishlist.html">İstək siyahısı</a>
      <a href="../Cart/Index.html">Səbət</a>
    </nav>
  </div>
  <div class="container site-footer__legal">
    <span>© 2026 NARIN</span>
    <span>Qiymətlər AZN ilə göstərilir, ƏDV daxildir</span>
  </div>
</footer>
<div class="toast" id="toast" role="status" aria-live="polite"></div>
`);
