# King Legacy Stock

เว็บแดชบอร์ดภาษาไทย/อังกฤษสำหรับจัดการสินค้า สต็อก งานฟาร์ม การคราฟต์ อัปเกรด ออเดอร์ และยอดขายของร้าน King Legacy ใช้งานได้ในเว็บเบราว์เซอร์ และมีตัวติดตั้ง Windows ที่เปิดเว็บทั้งชุดผ่าน WebView2

## ฟีเจอร์

- **Dashboard** — ดูยอดขาย สินค้าคงเหลือ กิจกรรมล่าสุด เช็กลิสต์รายวัน และสรุปชุมชน
- **สินค้า / Stock** — จัดการสินค้า หมวดหมู่ ราคา จำนวนคงเหลือ ความหายาก และค้นหาหรือกรองรายการ รวมถึงแก้ไขหลายรายการพร้อมกัน
- **งานฟาร์ม** — กำหนดบริการ ราคา และบันทึกประวัติงานฟาร์ม
- **สูตรคราฟต์และอัปเกรด** — ดูสูตรและวัตถุดิบ คำนวณจำนวนที่ทำได้ ตรวจสอบวัตถุดิบ และเพิ่มงานลงตะกร้า
- **ตะกร้าและออเดอร์** — รวมสินค้า/บริการ เลือกจำนวนหรือกรอกงบ คำนวณราคา และบันทึกออเดอร์พร้อมวันเวลาขายตามเวลาไทย
- **ประวัติการขายและรายงาน** — กรองตามวันที่ ดูยอดรวม จำนวนรายการ และค่าเฉลี่ย พร้อมบันทึกกิจกรรมในบัญชี
- **การตั้งค่าและสำรองข้อมูล** — เปลี่ยนภาษาและธีม ตั้งหมวดหมู่/แจ้งเตือนสต็อก ส่งออกหรือนำเข้า JSON และส่งออกสินค้า/ยอดขายเป็น CSV
- **บัญชีและชุมชน** — เข้าด้วย access key, ตั้งชื่อ/รูปโปรไฟล์, เลือกสถานะออนไลน์ และดู/เขียนรีวิว
- **ยืนยันตัวตนเพิ่มเติม** — เชื่อม Google หรือ Discord ได้โดยสมัครใจเพื่อแสดงชื่อเจ้าของคีย์และส่งข้อเสนอแนะ ไม่ใช่วิธีเข้าสู่ระบบแทน access key
- **Admin** — จัดการคีย์และอายุการใช้งาน ดูคำขอ/ข้อเสนอแนะ และประวัติอัปเดต ระบบวิเคราะห์ Admin ถูกปิดใช้งานในรุ่นปัจจุบัน

## เริ่มใช้งานในเครื่อง

ต้องติดตั้ง Node.js 18 ขึ้นไป:

```powershell
npm ci --include=dev
Copy-Item .env.example .env
npm run build
npm start
```

จากนั้นเปิด [http://localhost:3000](http://localhost:3000) ในเบราว์เซอร์

เซิร์ฟเวอร์ใช้พอร์ต 3000 หากไม่ได้กำหนด `PORT` ค่า Supabase และ OAuth ใน `.env.example` เว้นว่างไว้เพื่อความปลอดภัย เมื่อไม่มี Supabase credentials เซิร์ฟเวอร์จะใช้โหมด local JSON/key-file; หากต้องการบังคับใช้โหมดนี้ให้ตั้ง `SUPABASE_DISABLED=true` ใน `.env` การเข้าสู่ระบบยังต้องใช้ access key ที่ใช้งานได้

การตั้งค่า `.env` มีไว้สำหรับเครื่องพัฒนาเท่านั้น **ห้าม commit `.env` หรือใส่ secret ลงในโค้ดฝั่งเบราว์เซอร์**

## ฐานข้อมูลและการจัดเก็บข้อมูล

ระบบรองรับการจัดเก็บข้อมูลสองแบบ:

1. **Supabase** — ใช้เก็บบัญชี คีย์ สถานะบัญชี โปรไฟล์ ตัวตนที่ยืนยัน รีวิว และข้อมูลชุมชน เพื่อให้ข้อมูลบัญชีเดียวกันใช้ข้ามอุปกรณ์ได้
2. **Local JSON** — ใช้เป็น fallback สำหรับการพัฒนาในเครื่อง โดยข้อมูลเซิร์ฟเวอร์อยู่ใน `server/data.json` และคีย์อยู่ใน `server/keys/` กับ `server/key-archive/`

เมื่อเปิดใช้ Supabase เซิร์ฟเวอร์จะใช้ service-role key ซึ่งมีสิทธิ์สูงและต้องเก็บไว้ฝั่งเซิร์ฟเวอร์เท่านั้น สร้างตารางตาม [supabase/schema.sql](./supabase/schema.sql) และตั้ง `SUPABASE_URL` กับ `SUPABASE_SERVICE_ROLE_KEY` ใน environment variables หากต้องนำเข้าคีย์/ผู้ใช้จาก local JSON ให้ตรวจสอบข้อมูลก่อน แล้วรัน:

```powershell
npm run migrate:supabase
```

ข้อมูลร้านค้าถูกแยกตามเจ้าของบัญชี การสำรองข้อมูล JSON ไม่มี access key, session token หรือ credentials ของ OAuth/Supabase หลัง restore บัญชี Google/Discord ต้องยืนยันใหม่ ข้อมูลบัญชีและคีย์ในโหมด local เป็นข้อมูลส่วนตัว ห้ามเผยแพร่หรือ commit ขึ้น Git

## แอป Windows

แอป Windows บรรจุ HTML, CSS, JavaScript และรูปภาพของเว็บทั้งชุดไว้ในโปรแกรม WPF/WebView2 และเชื่อม API ออนไลน์เดิมผ่าน local server ในเครื่อง จึงใช้หน้าเว็บเดียวกันแทนการเขียนหน้าจอ native แยก

- ดาวน์โหลดตัวติดตั้ง Windows และ APK รุ่นล่าสุดจาก [GitHub Releases](https://github.com/IGH7021/IGH7021-King-Legacy-Stock/releases/tag/v4.67)
- รุ่นที่เผยแพร่มีสำเนา JSON แยกต่อบัญชีไว้ในโฟลเดอร์ที่เลือกได้จาก **Settings → General → Local data storage** (ค่าเริ่มต้น `%LOCALAPPDATA%\KingLegacyStock\Data`)
- ยังคงซิงก์กับ Supabase เพื่อใช้ข้ามอุปกรณ์ และตรวจข้อมูลจากอุปกรณ์อื่นทุก 30 วินาที
- ไฟล์ข้อมูลในเครื่องยังไม่ได้เข้ารหัส ควรเก็บไว้ในโฟลเดอร์ที่ป้องกันด้วยบัญชี Windows ของคุณ
- ต้องมี Microsoft Edge WebView2 Runtime
- เมื่อติดตั้งอยู่แล้ว ให้ปิดแอปแล้วเปิด `KingLegacyStock-Setup.exe` รุ่นใหม่ จากนั้นเลือกโฟลเดอร์เดิมเพื่ออัปเดตโดยไม่สร้างสำเนาใหม่

## แอป Android

แอป Android ใช้หน้าเว็บชุดเดียวกับเว็บไซต์ โดยบรรจุ HTML, CSS, JavaScript, รูปสินค้า และ Chart.js ไว้ในแอป ส่วนการเข้าสู่ระบบและ API ยังเชื่อมเซิร์ฟเวอร์ออนไลน์เดิม การล็อกอินออฟไลน์ใช้ได้เฉพาะคีย์ที่เคยยืนยันออนไลน์บนอุปกรณ์นั้น และการซิงก์/เข้าสู่ระบบครั้งแรกต้องใช้อินเทอร์เน็ต

แอปรองรับการย้อนกลับด้วยปุ่ม Android, เปิดลิงก์ภายนอกด้วยแท็บเบราว์เซอร์ และส่งออกไฟล์ผ่านเมนูแชร์ของ Android การยืนยัน OAuth จะกลับเข้าแอปด้วย custom URL scheme

แอปต้องใช้ Android 12 (API 31) ขึ้นไป ระบบจะปฏิเสธการติดตั้งบน Android รุ่นที่เก่ากว่านี้ ดาวน์โหลด APK รุ่นล่าสุดได้จาก [GitHub Releases v4.67](https://github.com/IGH7021/IGH7021-King-Legacy-Stock/releases/tag/v4.67) หากติดตั้งรุ่นเดิมไว้ ให้เปิด APK รุ่นใหม่และยืนยัน **Update** ใน Android Package Installer; ต้องใช้ application ID และ signing key เดียวกัน ซึ่ง build รุ่นนี้ใช้ debug signing key เดิมของเครื่อง build ไม่ใช่แพ็กเกจสำหรับ Google Play การล็อกอินด้วย GitHub บน Android ยังต้องใช้ backend ที่ deploy CORS สำหรับแอปแล้ว

### สร้าง APK สำหรับทดสอบ

ต้องใช้ Node.js 24 ขึ้นไป, JDK 21 และ Android SDK Platform/Build Tools API 36 โดยคำสั่ง build จะเตรียมและซิงก์ไฟล์เว็บ พร้อมกำหนดเวอร์ชัน Android จาก `APP_VERSION` ใน `js/data.js`:

```powershell
npm ci --include=dev
npm run mobile:android:debug
```

ไฟล์ APK สำหรับเผยแพร่อยู่ที่ `android/app/build/outputs/apk/debug/KingLegacyStock.apk` โดยไฟล์ `app-debug.apk` ยังคงเป็นผลลัพธ์ดั้งเดิมของ Gradle ทั้งสองใช้ debug signing และไม่ใช่แพ็กเกจลง Google Play; การเผยแพร่บน Play Store ต้องตั้งค่า release signing และบัญชีผู้พัฒนาก่อน

การเผยแพร่แต่ละเวอร์ชัน ให้อัปโหลด `KingLegacyStock-Setup.exe` และ `KingLegacyStock.apk` ไปยัง GitHub Release ที่ใช้ tag ตรงกับ `APP_VERSION` เท่านั้น ต้อง build APK ทุกเวอร์ชันด้วย signing key เดิมเพื่อให้อุปกรณ์อัปเดตทับได้ และห้าม commit หรือเผยแพร่ไฟล์ keystore

For each version, upload only `KingLegacyStock-Setup.exe` and `KingLegacyStock.apk` to the matching GitHub Release tag. Build every Android APK with the same signing key for in-place updates; never commit or publish the keystore.

APK ที่ build จาก GitHub Actions ใช้ signing key ชั่วคราวของ runner ห้ามอัปโหลดไฟล์นั้นไปยัง Release โดยตรง ให้ดาวน์โหลด artifact แล้วเซ็นในเครื่องด้วย key เดิมก่อน:

```powershell
New-Item -ItemType Directory -Force .\release-assets | Out-Null
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\resign-android-apk.ps1 `
  -InputApk .\KingLegacyStock.apk `
  -OutputApk .\release-assets\KingLegacyStock.apk
```

The GitHub Actions APK uses an ephemeral runner key and must not be published directly. Download the artifact and re-sign it locally with the existing key before adding it to a Release.

รายละเอียดการทำงานของ Node API และการตั้งค่า OAuth ดูที่ [server/README.md](./server/README.md)

## การเข้าสู่ระบบและ OAuth

- ผู้ใช้เข้าสู่ระบบด้วย access key ที่ยังไม่หมดอายุ
- GitHub OAuth จำกัดไว้สำหรับบัญชีผู้ดูแลที่ระบุใน `GITHUB_ADMIN_USERNAME`
- Google/Discord ใช้สำหรับยืนยันตัวตนเพิ่มเติมหลังเข้าสู่ระบบด้วย access key แล้วเท่านั้น
- ตั้งค่า client ID/secret และ `GITHUB_OAUTH_STATE_SECRET` ใน environment variables; secret ต้องอยู่ฝั่งเซิร์ฟเวอร์ ห้ามส่งผ่านหน้าเว็บหรือ commit ลง Git
- สำหรับ OAuth บน production ให้ใช้ HTTPS origin และตั้ง callback URL ให้ตรงกับ URL ของบริการ

## API โดยสรุป

API ทำงานบน Node server เดียวกับ static website:

| กลุ่ม | Endpoint ตัวอย่าง | หน้าที่ |
|---|---|---|
| ตั้งค่าเว็บ | `GET /api/config` | ตรวจว่ามีการตั้งค่า Supabase/OAuth ใดบ้าง |
| เข้าสู่ระบบ | `/api/auth/*` | ตรวจ access key, session, logout และ OAuth; `/api/auth/mobile-session` ใช้แลกโค้ดครั้งเดียวเมื่อ Admin กลับจาก GitHub OAuth เข้าแอป Android |
| ข้อมูลบัญชี | `GET/PUT /api/state` | โหลด/บันทึก workspace ของบัญชีที่เข้าสู่ระบบ |
| โปรไฟล์ | `GET/PUT /api/profile` | โหลด/บันทึกชื่อ สถานะ และรูปโปรไฟล์ |
| รีวิว/ชุมชน | `/api/reviews`, `/api/community`, `POST /api/presence` | รีวิว จำนวนผู้ใช้ และ heartbeat |
| คำขอ/ข้อเสนอแนะ | `/api/requests`, `/api/suggestions` | ส่งข้อความถึงผู้ดูแล โดยคำขอจำกัดวันละครั้งตามเวลาไทย |
| ผู้ดูแล | `/api/admin/*` | จัดการคีย์ กล่องข้อความ และการอัปเดต; analytics ปิดใช้งานในรุ่นปัจจุบัน |

คำขอที่ต้องใช้สิทธิ์จะตรวจ session/access key ฝั่งเซิร์ฟเวอร์ ไม่ควรเรียกใช้ API ด้วยการเชื่อถือข้อมูลเจ้าของบัญชีจาก browser เพียงอย่างเดียว

## ทดสอบและ Build

```powershell
npm test
npm run build
```

`npm test` ใช้ Node.js built-in test runner (`node --test`) ส่วน `npm run build` สร้าง Tailwind CSS สำหรับ production จาก `index.html` และ JavaScript ใน `js/` โดย `npm start` จะเสิร์ฟไฟล์ CSS ที่ build แล้ว

## Deploy บน Render

repository มี [render.yaml](./render.yaml) สำหรับ Node web service:

1. เชื่อม repository ใน Render แล้วสร้าง Blueprint
2. ตั้ง environment variables และ secrets ใน Render Dashboard หรือ Secret File เท่านั้น
3. รัน SQL schema ใน Supabase ก่อนเปิดฟีเจอร์ที่ต้องใช้ตารางเหล่านั้น
4. ตั้ง GitHub/Google/Discord OAuth callback ให้ตรงกับ HTTPS URL ของบริการ แล้วตรวจ `/api/config`

อย่า commit `.env`, `server/keys/*.json`, `server/key-archive/*.json`, `server/data.json` หรือ credentials ใด ๆ ตรวจประวัติ Git ด้วย เพราะ `.gitignore` ไม่ได้ลบไฟล์ที่เคย commit ไปแล้ว ดูขั้นตอนและข้อควรระวังเพิ่มเติมใน [server/README.md](./server/README.md)

## โครงสร้างโปรเจกต์

```text
index.html                 หน้าเว็บและโครงสร้าง UI
css/                       Tailwind input, generated CSS และ styles
js/                        ฟีเจอร์ฝั่ง browser: auth, stock, sales, reports, admin ฯลฯ
shared/                    ตัวช่วยตรวจสอบ state, เวลา และ Game Pass ที่ใช้ร่วมกัน
assets/products/           รูปสินค้า
server/server.js           static server, API, authentication และ persistence
server/                    local JSON/key data (ห้ามเผยแพร่ข้อมูลจริง)
supabase/schema.sql        schema และสิทธิ์ฐานข้อมูล
scripts/                   งาน migrate และเครื่องมือ
test/                      automated tests
desktop/                   แหล่ง build แอป Windows (อาจไม่มีใน branch ที่เผยแพร่)
```

## เอกสารและนโยบายความเป็นส่วนตัว

- [server/README.md](./server/README.md) — ตั้งค่า Supabase, OAuth, API และ Render
- [นโยบายความเป็นส่วนตัว](./privacy.html)

เว็บต้องส่ง HTML, CSS และ JavaScript ไปยัง browser เพื่อให้แสดงผลได้ ดังนั้นโค้ดฝั่ง client สามารถตรวจดูได้เสมอ อย่าใส่ secret หรือข้อมูลที่ต้องเก็บเป็นความลับลงในไฟล์เหล่านั้น
