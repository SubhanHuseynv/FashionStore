/* Serverə yazan sorğular. CSRF tokeni header elementindədir.
   Növbə ilə gedirlər: yeni qonağın ilk iki kliki paralel getsə, hərəsi ayrıca qonaq cookie-si alardı. */
Fashion.post = (function () {
  let last = Promise.resolve();
  return (url, data) => (last = last.catch(() => {}).then(() => Fashion.send(url, data)));
})();

Fashion.send = async function (url, data) {
  const response = await fetch(url, {
    method: 'POST',
    headers: { 'RequestVerificationToken': document.getElementById('siteHeader').dataset.token, 'X-Requested-With': 'fetch' },
    body: new URLSearchParams(data)
  });
  if (!response.ok) throw new Error(response.status);
  return response;
};

/* Başqa tablara yeni sayğacları bildirir. */
Fashion.tabs = 'BroadcastChannel' in window ? new BroadcastChannel('fs.shopping') : { postMessage() {} };

/* Səbət serverdədir; burada yalnız sayğac üçün ümumi say saxlanır. Say dəyişəndə `cart:changed` göndərilir. */
Fashion.CartService = (function () {
  let count = Number(document.getElementById('siteHeader').dataset.cartTotal);

  function setCount(value, broadcast = true) {
    count = value;
    document.dispatchEvent(new CustomEvent('cart:changed'));
    if (broadcast) Fashion.tabs.postMessage({ cart: value });
  }

  return {
    count: () => count,
    setCount,

    /** { succeeded, message, count } */
    async add(variantId, quantity) {
      const result = await (await Fashion.post(Fashion.config.routes.cartAdd, { variantId, quantity })).json();
      setCount(result.count);
      return result;
    }
  };
})();
