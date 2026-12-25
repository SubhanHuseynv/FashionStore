/* Kiçik ortaq köməkçilər. */
Fashion.utils = {
  /** HTML-ə yerləşdirilən mətnləri təhlükəsizləşdirir. */
  escape(value) {
    return String(value).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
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
