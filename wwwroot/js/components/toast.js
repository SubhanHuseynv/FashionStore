/* Qısa bildiriş. link = { href, text } istəyə bağlıdır. */
Fashion.components = Fashion.components || {};

Fashion.components.toast = (function () {
  let timer;
  return function (message, link) {
    const element = document.getElementById('toast');
    element.textContent = message;
    if (link) {
      const a = document.createElement('a');
      a.href = link.href;
      a.textContent = link.text;
      element.append(a);
    }
    element.classList.add('is-visible');
    clearTimeout(timer);
    timer = setTimeout(() => element.classList.remove('is-visible'), 4500);
  };
})();
