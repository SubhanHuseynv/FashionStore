/* PARTIAL: _Newsletter. Razor-a keçid: ilk iki və son sətri silib faylı _Newsletter.cshtml adlandırın. */
document.currentScript.insertAdjacentHTML('beforebegin', `
<section class="newsletter" aria-labelledby="newsletterTitle">
  <div class="container newsletter__inner">
    <div>
      <h2 id="newsletterTitle">Yeni kolleksiyadan ilk siz xəbər tutun</h2>
      <p>Ayda ən çoxu iki məktub: yeni gələnlər və endirimlər.</p>
    </div>
    <form class="newsletter__form" id="newsletterForm" novalidate>
      <div class="field">
        <label for="newsletterEmail">E-poçt ünvanı</label>
        <input type="email" id="newsletterEmail" name="Email" autocomplete="email" required>
        <p class="field__error" data-error-for="Email"></p>
      </div>
      <button class="btn" type="submit">Abunə ol</button>
      <p class="form-status" role="status"></p>
    </form>
  </div>
</section>
`);
