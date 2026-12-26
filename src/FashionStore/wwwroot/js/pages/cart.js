/* Səbət formalarını səhifəni yeniləmədən göndərir. Hesablama və HTML serverdədir. */
document.addEventListener('DOMContentLoaded', () => {
  const { CartService, components } = Fashion;
  const cart = document.getElementById('cart');
  let busy = false;

  cart.addEventListener('submit', async (event) => {
    const form = event.target.closest('[data-cart-form]');
    if (!form) return;
    event.preventDefault();
    if (busy) return;
    busy = true;
    const { submitter } = event;
    const data = new FormData(form);
    if (submitter?.name) data.append(submitter.name, submitter.value);
    try {
      cart.innerHTML = await Fashion.post(form.action, data);
      const { count, message } = cart.querySelector('[data-cart]').dataset;
      CartService.setCount(Number(count));
      if (message) components.toast(message);
      // Klaviatura fokusu eyni düymədə, o bağlanıbsa yanındakında qalır
      const button = submitter?.dataset.focus && cart.querySelector(`[data-focus="${submitter.dataset.focus}"]`);
      if (button) (button.disabled ? button.parentElement.querySelector('button:not(:disabled)') : button)?.focus();
    } catch (error) {
      components.toast(Fashion.errorText(error, 'Səbət yenilənmədi. Səhifəni yeniləyib təkrar cəhd edin.'));
    } finally {
      busy = false;
    }
  });
});
