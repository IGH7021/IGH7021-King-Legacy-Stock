import { App } from "@capacitor/app";
import { Browser } from "@capacitor/browser";
import { Capacitor } from "@capacitor/core";
import { Directory, Encoding, Filesystem } from "@capacitor/filesystem";
import { Share } from "@capacitor/share";
import { StatusBar, Style } from "@capacitor/status-bar";

const MOBILE_SCHEME = "com.igh7021.kinglegacystock:";
const isNative = Capacitor.isNativePlatform();

async function handleAppUrl(rawUrl) {
  if (!isNative || typeof rawUrl !== "string") return;
  let url;
  try {
    url = new URL(rawUrl);
  } catch (error) {
    console.error("Could not parse Android app link:", error);
    return;
  }
  if (url.protocol !== MOBILE_SCHEME) return;

  const code = url.searchParams.get("code");
  if (url.searchParams.get("github") === "code" && code) {
    try {
      const response = await fetch("/api/auth/mobile-session", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ code }),
      });
      const result = await response.json();
      if (!response.ok || !result.admin) throw new Error(result.error || "Admin session exchange failed.");
      await window.completeMobileAdminLogin?.(result);
    } catch (error) {
      console.error("Could not complete Android administrator sign-in:", error);
      window.showMobileAuthError?.();
    }
    return;
  }

  const identity = url.searchParams.get("identity");
  if (identity) {
    location.replace(`/Settings?identity=${encodeURIComponent(identity)}`);
    return;
  }
  const github = url.searchParams.get("github");
  if (github === "failed") location.replace("/?github=failed");
}

function updateStatusBar() {
  const isLight = document.documentElement.classList.contains("light");
  StatusBar.setBackgroundColor({ color: isLight ? "#f4f5fb" : "#0b0e1a" })
    .catch(error => console.warn("Could not update the Android status bar color:", error));
  StatusBar.setStyle({ style: isLight ? Style.Dark : Style.Light })
    .catch(error => console.warn("Could not update the Android status bar style:", error));
}

window.mobileNative = {
  isNative,
  openUrl: url => Browser.open({ url }),
  async shareFile(filename, content) {
    const file = await Filesystem.writeFile({
      path: filename,
      data: content,
      directory: Directory.Cache,
      encoding: Encoding.UTF8,
    });
    await Share.share({ title: filename, url: file.uri, dialogTitle: filename });
  },
};

if (isNative) {
  App.addListener("backButton", () => {
    if (document.body.classList.contains("nav-open")) {
      document.getElementById("mobile-menu-close")?.click();
      return;
    }
    const dialog = document.querySelector("dialog[open]");
    if (dialog) {
      dialog.close();
      return;
    }
    const activePage = document.querySelector(".page:not(.hidden)");
    if (activePage && activePage.id !== "page-dashboard") {
      history.back();
      return;
    }
    App.exitApp();
  }).catch(error => console.error("Could not register Android back navigation:", error));

  App.addListener("appUrlOpen", event => handleAppUrl(event.url))
    .catch(error => console.error("Could not register Android app links:", error));
  App.getLaunchUrl()
    .then(launch => handleAppUrl(launch?.url))
    .catch(error => console.error("Could not read the Android launch link:", error));

  document.addEventListener("click", event => {
    if (!(event.target instanceof Element)) return;
    const link = event.target.closest("a[href]");
    if (!link || link.origin === location.origin || !/^https?:$/.test(link.protocol)) return;
    event.preventDefault();
    Browser.open({ url: link.href }).catch(error => console.error("Could not open external link:", error));
  }, true);

  updateStatusBar();
  new MutationObserver(updateStatusBar).observe(document.documentElement, {
    attributes: true,
    attributeFilter: ["class"],
  });
}
