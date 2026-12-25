/* Kiçik ortaq köməkçilər. */
Fashion.utils = {
  /** HTML-ə yerləşdirilən mətnləri təhlükəsizləşdirir. */
  escape(value) {
    return String(value).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  },

  /** 129 -> "129,00 AZN" */
  price(amount) {
    return `${amount.toFixed(2).replace('.', ',')} ${Fashion.config.currency}`;
  },

  /** CDN şəklinin lazım olan ölçüsü (3:4). Lokal yollar dəyişmədən qayıdır. */
  image(src, width) {
    return src.includes('images.unsplash.com') ? `${src}&w=${width}&h=${Math.round(width * 4 / 3)}` : src;
  },

  /** Responsive <img>. */
  imageTag(src, alt, sizes, { className = '', lazy = true } = {}) {
    const url = (w) => Fashion.utils.escape(Fashion.utils.image(src, w));
    return `<img class="${className}" src="${url(700)}" srcset="${[400, 700, 1100].map((w) => `${url(w)} ${w}w`).join(', ')}"
      sizes="${sizes}" width="700" height="933" alt="${Fashion.utils.escape(alt)}"${lazy ? ' loading="lazy"' : ''} decoding="async">`;
  },

  productUrl(product) {
    return `${Fashion.config.routes.product}/${product.slug}`;
  },

  debounce(fn, delay) {
    let timer;
    return (...args) => { clearTimeout(timer); timer = setTimeout(() => fn(...args), delay); };
  }
};

/* localStorage sarğısı: bağlı və ya dolu olduqda səhifə dayanmır. */
Fashion.storage = {
  read(key, fallback) {
    try {
      const value = JSON.parse(localStorage.getItem(key));
      return value === null ? fallback : value;
    } catch { return fallback; }
  },
  write(key, value) {
    try { localStorage.setItem(key, JSON.stringify(value)); } catch { /* saxlanmadı, sessiya davam edir */ }
  }
};
