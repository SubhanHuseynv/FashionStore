document.addEventListener('DOMContentLoaded', () => {
  const order = Fashion.storage.read(Fashion.config.storageKeys.lastOrder, null);
  document.getElementById('orderView').hidden = !order;
  document.getElementById('orderEmpty').hidden = Boolean(order);
  if (!order) return;
  const set = (id, text) => { document.getElementById(id).textContent = text; };
  set('orderTitle', `Təşəkkür edirik, ${order.firstName}`);
  set('orderNumber', order.number);
  set('orderCount', `${order.itemCount} ədəd`);
  set('orderCity', order.city);
  set('orderDelivery', order.delivery);
  set('orderTotal', Fashion.utils.price(order.total));
});
