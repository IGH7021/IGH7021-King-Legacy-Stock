(() => {
  const isNativeAndroid = location.origin === "https://localhost";
  const apiBase = "https://igh7021-kinglegacy-stock.onrender.com";

  window.mobileApiUrl = path => isNativeAndroid ? new URL(path, apiBase).toString() : path;
  if (!isNativeAndroid) return;

  const nativeFetch = window.fetch.bind(window);
  window.fetch = (input, init = {}) => {
    const originalUrl = input instanceof Request ? input.url : String(input);
    const requestUrl = new URL(originalUrl, location.href);
    if (requestUrl.origin !== location.origin || !/^\/api(?:\/|$)/.test(requestUrl.pathname)) {
      return nativeFetch(input, init);
    }

    const apiUrl = new URL(`${requestUrl.pathname}${requestUrl.search}`, apiBase).toString();
    const headers = new Headers(input instanceof Request ? input.headers : undefined);
    new Headers(init.headers).forEach((value, name) => headers.set(name, value));
    headers.set("X-KLS-Mobile", "android");

    const options = { ...init, headers };
    if (!options.credentials || options.credentials === "same-origin") options.credentials = "include";
    return input instanceof Request
      ? nativeFetch(new Request(apiUrl, input), options)
      : nativeFetch(apiUrl, options);
  };
})();
