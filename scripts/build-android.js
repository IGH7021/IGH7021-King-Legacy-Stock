const fs = require("node:fs");
const { spawnSync } = require("node:child_process");
const path = require("node:path");

const root = path.resolve(__dirname, "..");
const androidDirectory = path.join(root, "android");
const appVersionSource = fs.readFileSync(path.join(root, "js", "data.js"), "utf8");
const version = appVersionSource.match(/const APP_VERSION = "V\.(\d+)\.(\d+)";/);
if (!version) throw new Error("Could not read the Android version from js/data.js.");

const versionName = `${version[1]}.${version[2]}`;
const versionCode = Number(version[1]) * 1000 + Number(version[2]);
const gradleArgs = [
  "assembleDebug",
  `-PappVersionCode=${versionCode}`,
  `-PappVersionName=${versionName}`,
];
const isWindows = process.platform === "win32";
const gradleCommand = isWindows ? path.join(androidDirectory, "gradlew.bat") : "bash";
// Android ZIP metadata requires Gregorian years; Thai JVM defaults otherwise exceed ZIP's year range.
const javaToolOptions = [
  process.env.JAVA_TOOL_OPTIONS,
  "-Duser.language=en",
  "-Duser.country=US",
].filter(Boolean).join(" ");
const result = spawnSync(gradleCommand, isWindows
  ? gradleArgs
  : [path.join(androidDirectory, "gradlew"), ...gradleArgs], {
  cwd: androidDirectory,
  stdio: "inherit",
  shell: isWindows,
  env: { ...process.env, JAVA_TOOL_OPTIONS: javaToolOptions },
});

if (result.error) throw result.error;
if (result.status !== 0) process.exit(result.status || 1);

console.log("Android APK: android/app/build/outputs/apk/debug/app-debug.apk");
