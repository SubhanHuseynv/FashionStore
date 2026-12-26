/* Kiçik ortaq köməkçilər. */
Fashion.utils = {
  debounce(fn, delay) {
    let timer;
    return (...args) => { clearTimeout(timer); timer = setTimeout(() => fn(...args), delay); };
  }
};

/* Bütün fetch sorğuları buradan keçir və cavabın mətnini qaytarır.
   Şəbəkə donanda düymələr bağlı qalmasın deyə 15 saniyədən sonra sorğu dayandırılır.
   Xəta: status (server cavab verib) və ya timedOut. Çağıranın signal-ı sorğunu ləğv edəndə AbortError olur. */
Fashion.request = async function (url, { signal, ...options } = {}) {
  const controller = new AbortController();
  const abort = () => controller.abort();
  let timedOut = false;
  const timer = setTimeout(() => { timedOut = true; abort(); }, Fashion.config.requestTimeout);
  if (signal?.aborted) abort();
  signal?.addEventListener('abort', abort);
  try {
    const response = await fetch(url, { ...options, signal: controller.signal });
    if (!response.ok) throw Object.assign(new Error(`HTTP ${response.status}`), { status: response.status });
    return await response.text();
  } catch (error) {
    throw timedOut ? Object.assign(new Error('Timeout'), { timedOut: true }) : error;
  } finally {
    clearTimeout(timer);
    signal?.removeEventListener('abort', abort);
  }
};

/** İstifadəçiyə nə etməli olduğunu deyən mətn; başqa xətalarda fallback. */
Fashion.errorText = (error, fallback) => {
  if (error.status === 429) return 'Çox tez-tez cəhd etdiniz. Bir dəqiqə gözləyib təkrar cəhd edin.';
  if (error.timedOut) return 'Server cavab vermir. İnterneti yoxlayın və səhifəni yeniləyin.';
  return fallback;
};
