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
