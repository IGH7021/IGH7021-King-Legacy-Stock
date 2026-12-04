const fs = require("node:fs");
const path = require("node:path");

const root = path.resolve(__dirname, "..");
const output = path.join(root, "mobile", "www");
const dataSource = fs.readFileSync(path.join(root, "js", "data.js"), "utf8");
const version = dataSource.match(/const APP_VERSION = "V\.(\d+)\.(\d+)";/);
if (!version) throw new Error("Could not read the mobile version from js/data.js.");
const appVersion = `${version[1]}.${version[2]}`;

fs.rmSync(output, { recursive: true, force: true });
fs.mkdirSync(output, { recursive: true });

for (const file of ["index.html", "privacy.html", "404.html"]) {
  fs.copyFileSync(path.join(root, file), path.join(output, file));
}

for (const directory of ["assets", "css", "js", "shared"]) {
  fs.cpSync(path.join(root, directory), path.join(output, directory), { recursive: true });
}

const chartBundle = path.join(root, "node_modules", "chart.js", "dist", "chart.umd.js");
if (!fs.existsSync(chartBundle)) {
  throw new Error("Chart.js is missing. Run npm ci before preparing the Android app.");
}
const vendorDirectory = path.join(output, "assets", "vendor");
fs.mkdirSync(vendorDirectory, { recursive: true });
fs.copyFileSync(chartBundle, path.join(vendorDirectory, "chart.umd.js"));

const indexPath = path.join(output, "index.html");
let html = fs.readFileSync(indexPath, "utf8");
html = html.replace(
  "https://cdnjs.cloudflare.com/ajax/libs/Chart.js/4.4.0/chart.umd.min.js",
  `assets/vendor/chart.umd.js?v=${appVersion}`,
);

const runtimeTag = `<script defer src="js/mobile-runtime.js?v=${appVersion}"></script>`;
if (!html.includes(runtimeTag)) {
  throw new Error("The mobile runtime script tag is missing from index.html.");
}
html = html.replace(
  runtimeTag,
  `<script defer src="js/mobile-native.js?v=${appVersion}"></script>\n${runtimeTag}`,
);
fs.writeFileSync(indexPath, html);

require("esbuild").buildSync({
  entryPoints: [path.join(root, "mobile", "native-entry.js")],
  bundle: true,
  format: "iife",
  platform: "browser",
  target: ["es2020"],
  outfile: path.join(output, "js", "mobile-native.js"),
});

console.log(`Prepared Android web assets in ${path.relative(root, output)}.`);
