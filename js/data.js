const STORAGE_KEY = "igh_kinglegacy_state";
const THEME_KEY = "igh_theme";
const LANG_KEY = "igh_lang";
const APP_VERSION = "V.4.68";
const STATE_SCHEMA_VERSION = 6;
const APP_CHANGELOG = [
  {
    version: "V.4.68",
    date: "2026-12-04",
    changes: {
      th: [
        "ปรับหน้าเว็บและแอปให้โหลดไฟล์ JavaScript เวอร์ชันล่าสุด และไม่แจ้งบันทึกสูตรคราฟสำเร็จหากจัดเก็บข้อมูลไม่สำเร็จ",
        "ปรับขั้นต่ำแอป Android เป็น Android 8 (API 26) และเซ็น APK ให้รองรับ Android รุ่นดังกล่าว",
      ],
      en: [
        "Refreshes cached web and app scripts and prevents a false success message when a crafting recipe cannot be saved.",
        "Lowers the Android minimum to Android 8 (API 26) and signs the APK for compatibility with those devices.",
      ],
    },
  },
  {
    version: "V.4.67",
    date: "2026-12-04",
    changes: {
      th: [
        "แก้ไขฟอร์มให้เพิ่มสูตรคราฟใหม่ได้ตามปกติ",
        "เพิ่มหน้าต่างเลือกตำแหน่งบันทึกไฟล์ส่งออกในแอป Windows และแสดงสถิติยอดขายวันนี้ 4 รายการอีกครั้ง",
        "เพิ่มการอัปเดตทับโปรแกรม Windows และกำหนด Android API 36 สำหรับการ build APK รุ่นนี้",
      ],
      en: [
        "Fixed the recipe editor so new crafting recipes can be added successfully.",
        "Added a save-location picker for exported files in the Windows app and restored all four daily sales statistics.",
        "Enabled in-place Windows app updates and built this APK with Android API 36.",
      ],
    },
  },
  {
    version: "V.4.66",
    date: "2026-12-04",
    changes: {
      th: [
        "กำหนดให้แอป Android รองรับ Android 12 (API 31) ขึ้นไปเท่านั้น",
      ],
      en: [
        "Set Android 12 (API 31) as the minimum supported version.",
      ],
    },
  },
  {
    version: "V.4.65",
    date: "2026-12-04",
    changes: {
      th: [
        "เพิ่มแอป Android ที่บรรจุหน้าเว็บและไฟล์หลักไว้ในแอป พร้อมปรับการย้อนกลับ ดาวน์โหลดไฟล์ และเข้าสู่ระบบ OAuth สำหรับมือถือ",
      ],
      en: [
        "Added an Android app bundling the website and its core assets, with mobile back navigation, file sharing, and OAuth sign-in handoff.",
      ],
    },
  },
  {
    version: "V.4.64",
    date: "2026-12-03",
    changes: {
      th: [
        "ปรับราคาขายสูตรคราฟและจำนวนชิ้นคราฟพร้อมกันได้แม่นยำกว่าเดิม",
        "ดึงสูตรวัตถุดิบคราฟเฉพาะที่ต้องคราฟเท่านั้นเข้ามาอัตโนมัติ และแสดงเฉพาะชื่อเมื่อตอนนี้ยังไม่มีสูตร",
        "คงหมวดหมู่เดิมระหว่างแก้ไขสินค้าและเพิ่มสถิติรายการขายรายวันกลับมา 4 การ์ด",
        "แก้การสำรองข้อมูลให้ทำงานแม้ดึงข้อมูลบัญชีหรือเชื่อมอินเทอร์เน็ตไม่ได้",
        "ปรับออฟไลน์และหน้าติดตั้ง Windows ให้ใช้งานสบายขึ้น",
      ],
      en: [
        "Improved crafting sale prices and batch quantities.",
        "Automatically loads nested recipes for craft-only ingredients and shows a name-only entry when no recipe is available.",
        "Preserves product categories during editing and restores four today-sales cards.",
        "Made account backup export resilient to offline identity API failures.",
        "Improved offline use and the Windows installer experience.",
      ],
    },
  },
  {
    version: "V.4.63",
    date: "2026-11-19",
    changes: {
      th: [
        "เพิ่มช่องกำหนดวันที่และเวลาขายในตะกร้า ใช้เวลาไทยและตั้งเป็นเวลาปัจจุบันได้",
      ],
      en: [
        "Added a Thailand-time sale date and time field to the order cart, with a shortcut to use the current time.",
      ],
    },
  },
  {
    version: "V.4.62",
    date: "2026-11-19",
    changes: {
      th: [
        "ปรับเมนูเลือกให้ไม่ถูกตัดขอบหรือจมหลังโมดัล พร้อมรองรับรายการที่เพิ่มภายหลังและการใช้งานด้วยคีย์บอร์ด",
        "ปรับแท็บเลือกจำนวน/งบและจัดการ์ดสินค้าใหม่ให้ไม่เบียดกันบนจอแคบ",
      ],
      en: [
        "Updated select menus to avoid clipping and layering issues, including dynamically added options and keyboard use.",
        "Refined the count/budget tabs and product grid for narrow screens.",
      ],
    },
  },
  {
    version: "V.4.61",
    date: "2026-11-19",
    changes: {
      th: [
        "เพิ่มหน้าต่างเพิ่มสินค้าลงตะกร้า เลือกกรอกจำนวนชิ้นหรือกำหนดงบเพื่อคำนวณจำนวนตามเรทราคาตั้งต้น",
      ],
      en: [
        "Added a cart dialog with item-count and budget modes that calculate using the configured product rate.",
      ],
    },
  },
  {
    version: "V.4.60",
    date: "2026-11-18",
    changes: {
      th: [
        "ปรับตะกร้าให้ใช้ราคาตั้งต้นจากสินค้าและบริการโดยอัตโนมัติ พร้อมลดช่องกรอกที่ซ้ำซ้อน",
        "ปรับช่องจำนวนและฟอร์มอัปเกรดให้มีพื้นที่เหมาะสมบนจอขนาดต่าง ๆ",
      ],
      en: [
        "Cart now uses configured product and service prices automatically with fewer redundant inputs.",
        "Improved quantity controls and upgrade form spacing across screen sizes.",
      ],
    },
  },
  {
    version: "V.4.58",
    date: "2026-11-18",
    changes: {
      th: [
        "เพิ่มสูตรย่อยที่ผูกกับวัตถุดิบคราฟต์ เช่น Fortune Tales และคำนวณวัตถุดิบแทนให้อัตโนมัติ",
        "ตะกร้าแสดงรูปสินค้า เพิ่มทางลัดเพิ่มสูตรคราฟต์/อัปเกรด และคำนวณราคาวัตถุดิบตามเรทต่อชิ้น",
        "ย้ายฟอร์มอัปเกรดขึ้นด้านบน เรียงไอเทมตามระดับ และเพิ่มยอดขายเฉลี่ยต่อวัน",
        "เพิ่มตัวกรองกิจกรรมตามช่วงเวลา พร้อมบันทึกการเพิ่ม แก้ไข และลบสูตรคราฟต์",
      ],
      en: [
        "Added linked sub-recipes for craft-only ingredients such as Fortune Tales, with automatic material calculation.",
        "Cart now shows product images, adds crafting/upgrade shortcuts, and uses each item's configured unit rate.",
        "Moved the upgrade form up, sorted items by rarity, and added average daily sales.",
        "Added activity filters by time range and logs for creating, editing, and deleting recipes.",
      ],
    },
  },
  {
    version: "V.4.57",
    date: "2026-11-18",
    changes: {
      th: [
        "ปรับปุ่มกลับด้านบน ตะกร้า และแถบเลือกสินค้าให้ติดตามหน้าจอ",
        "เพิ่มสูตรคราฟต์ทางเลือก สูตรอัปเกรดหลายขั้น และสรุปยอดขายตามวันที่",
        "ย้ายเช็กลิสต์ประจำวันมาไว้ใต้สถิติวันนี้",
      ],
      en: [
        "Made Back to Top, the cart, and product-selection tools easier to reach while scrolling.",
        "Added alternative crafting recipes, multi-stage upgrades, and date-range sales summaries.",
        "Moved the daily checklist below today's statistics.",
      ],
    },
  },
];

const CATEGORY_ICONS = {
  "ดาบ": "🗡️",
  "ผลปีศาจ": "🍇",
  "ของวัตถุดิบ": "🪵",
  "ของแต่ง": "🎩",
  "Game Pass": "🎟️",
  "อื่นๆ": "📦",
};

const CATEGORY_ORDER = ["ดาบ", "ผลปีศาจ", "ของวัตถุดิบ", "ของแต่ง", "Game Pass", "อื่นๆ"];

const RARITY_ORDER = ["limited","mythical","legendary","epic","rare","uncommon","common","none"];
const RARITY_COLORS = {
  limited:   "bg-yellow-500/15 text-yellow-300 border-yellow-500/30",
  mythical:  "bg-fuchsia-500/15 text-fuchsia-300 border-fuchsia-500/30",
  legendary: "bg-red-500/15 text-red-300 border-red-500/30",
  epic:      "bg-purple-500/15 text-purple-300 border-purple-500/30",
  rare:      "bg-cyan-500/15 text-cyan-300 border-cyan-500/30",
  uncommon:  "bg-green-500/15 text-green-300 border-green-500/30",
  common:    "bg-slate-300/15 text-slate-200 border-slate-300/30",
  none:      "bg-slate-600/15 text-slate-400 border-slate-600/30",
};

const CRAFT_OUTPUT_ITEMS = [
  "Abyss Stone", "Acrospear", "Aqua Gem", "Blaze Stone", "Bloodthirsty Stone",
  "Charm Stone", "Dark Stone", "Disillusion Stone", "Eye of Acro", "Gale Stone",
  "Glacier Stone", "Heart of Sea", "Life Stone", "Light Stone", "Poison Stone",
  "Spark Stone", "Tempestas Stone", "Chronicles Lore", "Essence Book", "Fate Book", "Fortune Tales",
];
const CRAFT_ONLY_CATALOG_ITEMS = ["Eye of Acro", "Fortune Tales", "Heart of Sea"];

const RECIPES = [
  { name: "Abyss Stone", rarity: "mythical", ingredients: [["Twilights Orb", 5], ["Dark Beards Totem", 4], ["Seas Wraith", 3], ["Dragon Scale", 35], ["Pile of Bones", 250]] },
  { name: "Acrospear", rarity: "legendary", ingredients: [["Eye of Acro", 5], ["Dragon Fang", 25], ["Iron Ingot", 10]] },
  { name: "Aqua Gem", rarity: "rare", ingredients: [["Coral", 10], ["Pearl", 5], ["Sea Artifact", 2]] },
  { name: "Blaze Stone", rarity: "mythical", ingredients: [["Essence of Fire", 5], ["Magma Crystal", 10], ["Obsidian", 20]] },
  { name: "Bloodthirsty Stone", rarity: "mythical", ingredients: [["Sea Kings Blood", 5], ["Sharks Canine", 25], ["Leather", 10]] },
  { name: "Charm Stone", rarity: "legendary", ingredients: [["Lost Ruby", 5], ["Fortune Tales", 10], ["Pearl", 10]] },
  { name: "Dark Stone", rarity: "legendary", ingredients: [["Noir Pearl", 5], ["Undeads Ooze", 20], ["Void Core", 5]] },
  { name: "Disillusion Stone", rarity: "legendary", ingredients: [["Luciduss Totem", 5], ["Trickshard", 10], ["Ice Crystal", 10]] },
  { name: "Eye of Acro", rarity: "epic", ingredients: [["Eye of Acro", 3], ["Fresh Fish", 10], ["Crab Meat", 10]] },
  { name: "Gale Stone", rarity: "legendary", ingredients: [["Sea Kings Fin", 15], ["Angelics Feather", 10], ["Voltix", 5]] },
  { name: "Glacier Stone", rarity: "legendary", ingredients: [["Ice Crystal", 20], ["Hydras Tail", 10], ["Essence Book", 5]] },
  { name: "Heart of Sea", rarity: "epic", ingredients: [["Heart of Sea", 3], ["Krakens Ink", 10], ["Sea Artifact", 5]] },
  { name: "Life Stone", rarity: "legendary", ingredients: [["Phoenixs Tear", 10], ["Fresh Fish", 20], ["Angelics Feather", 5]] },
  { name: "Light Stone", rarity: "legendary", ingredients: [["Light", 5], ["Aqua Gem", 10], ["Essence Book", 5]] },
  { name: "Poison Stone", rarity: "legendary", ingredients: [["Undeads Ooze", 15], ["Serpent Fin", 10], ["Krakens Ink", 5]] },
  { name: "Spark Stone", rarity: "legendary", ingredients: [["Voltix", 15], ["Copper Key", 5], ["Gunpowder", 10]] },
  { name: "Tempestas Stone", rarity: "mythical", ingredients: [["Voltix", 20], ["Sea Kings Fin", 15], ["Heart of Sea", 5]] },
  { name: "Chronicles Lore", rarity: "legendary", ingredients: [["Fortune Tales", 1], ["Hydras Tail", 1], ["Heart of Sea", 1], ["Aqua Gem", 1], ["Sea Artifact", 10]] },
  { name: "Essence Book", rarity: "mythical", ingredients: [["Sharks Canine", 1], ["Fate Book", 1], ["Gunpowder", 2], ["Fresh Fish", 10], ["Leather", 15]] },
  { name: "Fate Book", rarity: "rare", ingredients: [["Gunpowder", 1], ["Log", 15], ["Angelics Feather", 10]] },
  { name: "Fortune Tales", rarity: "legendary", ingredients: [["Seas Wraith", 1], ["Essence Book", 1], ["Dragon Scale", 1], ["Fresh Fish", 10], ["Carrot", 15]] },
];

const RAW_CATALOG = [
  ["Angelics Feather","ของวัตถุดิบ",300.0,"assets/products/material/Angelics_Feather.png","none"],
  ["Aqua Gem","ของวัตถุดิบ",2.0,"assets/products/material/Aqua_Gem.png","none"],
  ["Bread Crumbs","ของวัตถุดิบ",5,"assets/products/material/Bread_Crumbs.png","none"],
  ["Carrot","ของวัตถุดิบ",1000.0,"assets/products/material/Carrot.png","none"],
  ["Chronicles Lore","ของวัตถุดิบ",5,"assets/products/material/Chronicles_Lore.png","none"],
  ["Copper Key","ของวัตถุดิบ",5,"assets/products/material/Copper_Key.png","none"],
  ["Coral","ของวัตถุดิบ",30.0,"assets/products/material/Coral.png","none"],
  ["Crab Meat","ของวัตถุดิบ",0.2,"assets/products/material/Crab_Meat.png","none"],
  ["Crustar","ของวัตถุดิบ",5,"assets/products/material/Crustar.png","none"],
  ["Dark Beards Totem","ของวัตถุดิบ",15.0,"assets/products/material/Dark_Beards_Totem.png","none"],
  ["Dragon Fang","ของวัตถุดิบ",0.04,"assets/products/material/Dragon_Fang.png","none"],
  ["Dragon Scale","ของวัตถุดิบ",3.0,"assets/products/material/Dragon_Scale.png","none"],
  ["Dragons Orb","ของวัตถุดิบ",3.0,"assets/products/material/Dragons_Orb.png","none"],
  ["Essence Book","ของวัตถุดิบ",5,"assets/products/material/Essence_Book.png","none"],
  ["Essence of Fire","ของวัตถุดิบ",3.0,"assets/products/material/Essence_of_Fire.png","none"],
  ["Eye of Acro","ของวัตถุดิบ",5,"assets/products/material/Eye_of_Acro.png","none"],
  ["Fate Book","ของวัตถุดิบ",5,"assets/products/material/Fate_Book.png","none"],
  ["Fortune Tales","ของวัตถุดิบ",5,"assets/products/material/Fortune_Tales.png","none"],
  ["Fragment","ของวัตถุดิบ",5,"assets/products/material/Fragment.png","none"],
  ["Fresh Fish","ของวัตถุดิบ",300.0,"assets/products/material/Fresh_Fish.png","none"],
  ["Gunpowder","ของวัตถุดิบ",150.0,"assets/products/material/Gunpowder.png","none"],
  ["Heart of Sea","ของวัตถุดิบ",5,"assets/products/material/Heart_of_Sea.png","none"],
  ["Hydras Tail","ของวัตถุดิบ",0.1,"assets/products/material/Hydras_Tail.png","none"],
  ["Ice Crystal","ของวัตถุดิบ",10.0,"assets/products/material/Ice_Crystal.png","none"],
  ["Iridium Key","ของวัตถุดิบ",5,"assets/products/material/Iridium_Key.png","none"],
  ["Iron Ingot","ของวัตถุดิบ",1000.0,"assets/products/material/Iron_Ingot.png","none"],
  ["Krakens Ink","ของวัตถุดิบ",0.2,"assets/products/material/Krakens_Ink.png","none"],
  ["Leather","ของวัตถุดิบ",300.0,"assets/products/material/Leather.png","none"],
  ["Log","ของวัตถุดิบ",100.0,"assets/products/material/Log.png","none"],
  ["Lost Ruby","ของวัตถุดิบ",3.0,"assets/products/material/Lost_Ruby.png","none"],
  ["Luciduss Totem","ของวัตถุดิบ",15.0,"assets/products/material/Luciduss_Totem.png","none"],
  ["Magma Crystal","ของวัตถุดิบ",10.0,"assets/products/material/Magma_Crystal.png","none"],
  ["Noir Pearl","ของวัตถุดิบ",5,"assets/products/material/Noir_Pearl.png","none"],
  ["Obsidian","ของวัตถุดิบ",5,"assets/products/material/Obsidian.png","none"],
  ["Pearl","ของวัตถุดิบ",5.0,"assets/products/material/Pearl.png","none"],
  ["Phoenixs Tear","ของวัตถุดิบ",0.1,"assets/products/material/Phoenixs_Tear.png","none"],
  ["Pile of Bones","ของวัตถุดิบ",1000.0,"assets/products/material/Pile_of_Bones.png","none"],
  ["Platinum Key","ของวัตถุดิบ",5,"assets/products/material/Platinum_Key.png","none"],
  ["Rusted Scrap","ของวัตถุดิบ",1000.0,"assets/products/material/Rusted_Scrap.png","none"],
  ["Samurais Bandage","ของวัตถุดิบ",3.0,"assets/products/material/Samurais_Bandage.png","none"],
  ["Sea Artifact","ของวัตถุดิบ",500.0,"assets/products/material/Sea_Artifact.png","none"],
  ["Sea Kings Blood","ของวัตถุดิบ",3.0,"assets/products/material/Sea_Kings_Blood.png","none"],
  ["Sea Kings Fin","ของวัตถุดิบ",0.3333333333333333,"assets/products/material/Sea_Kings_Fin.png","none"],
  ["Seas Wraith","ของวัตถุดิบ",3.0,"assets/products/material/Seas_Wraith.png","none"],
  ["Serpent Fin","ของวัตถุดิบ",0.2,"assets/products/material/Serpent_Fin.png","none"],
  ["Severed Kraken","ของวัตถุดิบ",0.2,"assets/products/material/Severed_Kraken.png","none"],
  ["Sharks Canine","ของวัตถุดิบ",3.0,"assets/products/material/Sharks_Canine.png","none"],
  ["Sharks Fin","ของวัตถุดิบ",30.0,"assets/products/material/Sharks_Fin.png","none"],
  ["Thiefs rag","ของวัตถุดิบ",300.0,"assets/products/material/Thiefs_rag.png","none"],
  ["Trickshard","ของวัตถุดิบ",5,"assets/products/material/Trickshard.png","none"],
  ["Twilights Orb","ของวัตถุดิบ",2.0,"assets/products/material/Twilights_Orb.png","none"],
  ["Undeads Ooze","ของวัตถุดิบ",300.0,"assets/products/material/Undeads_Ooze.png","none"],
  ["Vampires Vital fluid","ของวัตถุดิบ",3.0,"assets/products/material/Vampires_Vital_fluid.png","none"],
  ["Void Core","ของวัตถุดิบ",5,"assets/products/material/Void_Core.png","none"],
  ["Voltix","ของวัตถุดิบ",5,"assets/products/material/Voltix.png","none"],
  ["Abyss Sentinel Armor","ของแต่ง",0.06666666666666667,"assets/products/accessory/Abyss_Sentinel_Armor.png","epic"],
  ["Blue Admiral Coat","ของแต่ง",0.06666666666666667,"assets/products/accessory/Blue_Admiral_Coat.png","epic"],
  ["Blue Scarf","ของแต่ง",0.06666666666666667,"assets/products/accessory/Blue_Scarf.png","epic"],
  ["Dragon Necklace","ของแต่ง",0.06666666666666667,"assets/products/accessory/Dragon_Necklace.png","legendary"],
  ["Flame Hair","ของแต่ง",0.06666666666666667,"assets/products/accessory/Flame_Hair.png","epic"],
  ["Floffy Glasses","ของแต่ง",0.06666666666666667,"assets/products/accessory/Floffy_Glasses.png","legendary"],
  ["Hefty Coat","ของแต่ง",0.06666666666666667,"assets/products/accessory/Hefty_Coat.png","epic"],
  ["Inferno Cloak","ของแต่ง",0.06666666666666667,"assets/products/accessory/Inferno_Cloak.png","legendary"],
  ["Lucidus Coat","ของแต่ง",0.06666666666666667,"assets/products/accessory/Lucidus_Coat.png","epic"],
  ["Oceanic Tanto","ของแต่ง",0.06666666666666667,"assets/products/accessory/Oceanic_Tanto.png","legendary"],
  ["Oceanic Tentacle","ของแต่ง",0.06666666666666667,"assets/products/accessory/Oceanic_Tentacle.png","epic"],
  ["Pondere Coat","ของแต่ง",0.06666666666666667,"assets/products/accessory/Pondere_Coat.png","rare"],
  ["Sally Crown","ของแต่ง",0.05,"assets/products/accessory/Sally_Crown.png","epic"],
  ["Sea King Jaw","ของแต่ง",0.06666666666666667,"assets/products/accessory/Sea_King_Jaw.png","epic"],
  ["Tengu Mask","ของแต่ง",0.1,"assets/products/accessory/Tengu_Mask.png","epic"],
  ["Tomoe Taiko","ของแต่ง",0.06666666666666667,"assets/products/accessory/Tomoe_Taiko.png","epic"],
  ["Water Hydra Mask","ของแต่ง",0.06666666666666667,"assets/products/accessory/Water_Hydra_Mask.png","epic"],
  ["Water Kimono","ของแต่ง",0.025,"assets/products/accessory/Water_Kimono.png","epic"],
  ["Acroscyth","ดาบ",0.04,"assets/products/sword/Acroscyth.png","legendary"],
  ["Adventure Knife","ดาบ",0.2,"assets/products/sword/Adventure_Knife.png","rare"],
  ["Anubis Axe","ดาบ",0.2,"assets/products/sword/Anubis_Axe.png","uncommon"],
  ["Apollos","ดาบ",0.1,"assets/products/sword/Apollos.png","epic"],
  ["Aquatic Anchor","ดาบ",0.06666666666666667,"assets/products/sword/Aquatic_Anchor.png","epic"],
  ["Authentic Mace","ดาบ",0.1,"assets/products/sword/Authentic_Mace.png","epic"],
  ["Authentic Triple Katana","ดาบ",0.06666666666666667,"assets/products/sword/Authentic_Triple_Katana.png","legendary"],
  ["Avalon","ดาบ",0.06666666666666667,"assets/products/sword/Avalon.png","legendary"],
  ["Bone Scythe","ดาบ",0.06666666666666667,"assets/products/sword/Bone_Scythe.png","limited"],
  ["Cookie Sword","ดาบ",0.06666666666666667,"assets/products/sword/Cookie_Sword.png","epic"],
  ["Crimson Scarf","ดาบ",0.06666666666666667,"assets/products/sword/Crimson_Scarf.png","epic"],
  ["Dark Beard Hat","ดาบ",0.06666666666666667,"assets/products/sword/Dark_Beard_Hat.png","legendary"],
  ["Dawnbreaker","ดาบ",0.06666666666666667,"assets/products/sword/Dawnbreaker.png","legendary"],
  ["Daybreak Cleaver","ดาบ",0.06666666666666667,"assets/products/sword/Daybreak_Cleaver.png","epic"],
  ["Dragons Standard","ดาบ",0.1,"assets/products/sword/Dragons_Standard.png","epic"],
  ["Ethereal","ดาบ",0.04,"assets/products/sword/Ethereal.png","legendary"],
  ["Hell Sword","ดาบ",0.1,"assets/products/sword/Hell_Sword.png","epic"],
  ["Kioru V2","ดาบ",0.06666666666666667,"assets/products/sword/Kioru_V2.png","legendary"],
  ["Longaevus","ดาบ",0.06666666666666667,"assets/products/sword/Longaevus.png","legendary"],
  ["Metal Trident","ดาบ",0.06666666666666667,"assets/products/sword/Metal_Trident.png","epic"],
  ["Muramasa","ดาบ",0.06666666666666667,"assets/products/sword/Muramasa.png","legendary"],
  ["Phoenix Blade","ดาบ",0.06666666666666667,"assets/products/sword/Phoenix_Blade.png","epic"],
  ["Pumpkin Smasher","ดาบ",0.06666666666666667,"assets/products/sword/Pumpkin_Smasher.png","limited"],
  ["Quake Spear","ดาบ",0.06666666666666667,"assets/products/sword/Quake_Spear.png","epic"],
  ["Riptide Slayer","ดาบ",0.06666666666666667,"assets/products/sword/Riptide_Slayer.png","legendary"],
  ["Saber","ดาบ",0.06666666666666667,"assets/products/sword/Saber.png","legendary"],
  ["Scepters of Flame","ดาบ",0.06666666666666667,"assets/products/sword/Scepters_of_Flame.png","epic"],
  ["Soul Cane","ดาบ",0.1,"assets/products/sword/Soul_Cane.png","epic"],
  ["Allo","ผลปีศาจ",0.06666666666666667,"assets/products/fruit/Allo.png","rare"],
  ["Brachio","ผลปีศาจ",0.06666666666666667,"assets/products/fruit/Brachio.png","rare"],
  ["Buddha","ผลปีศาจ",0.14285714285714285,"assets/products/fruit/Buddha.png","rare"],
  ["Control","ผลปีศาจ",0.14285714285714285,"assets/products/fruit/Control.png","rare"],
  ["Dough","ผลปีศาจ",0.06666666666666667,"assets/products/fruit/Dough.png","legendary"],
  ["Dragon","ผลปีศาจ",0.05,"assets/products/fruit/Dragon.png","legendary"],
  ["Flame","ผลปีศาจ",0.1,"assets/products/fruit/Flame.png","epic"],
  ["Gas","ผลปีศาจ",0.1,"assets/products/fruit/Gas.png","epic"],
  ["Gate","ผลปีศาจ",0.06666666666666667,"assets/products/fruit/Gate.png","legendary"],
  ["Gold","ผลปีศาจ",0.1,"assets/products/fruit/Gold.png","epic"],
  ["Gravity","ผลปีศาจ",0.14285714285714285,"assets/products/fruit/Gravity.png","rare"],
  ["Ice","ผลปีศาจ",0.1,"assets/products/fruit/Ice.png","epic"],
  ["Light","ผลปีศาจ",0.1,"assets/products/fruit/Light.png","epic"],
  ["Love","ผลปีศาจ",0.2,"assets/products/fruit/Love.png","uncommon"],
  ["Magma","ผลปีศาจ",0.1,"assets/products/fruit/Magma.png","epic"],
  ["Magnet","ผลปีศาจ",0.1,"assets/products/fruit/Magnet.png","epic"],
  ["Mammoth","ผลปีศาจ",0.06666666666666667,"assets/products/fruit/Mammoth.png","rare"],
  ["Phoenix","ผลปีศาจ",0.06666666666666667,"assets/products/fruit/Phoenix.png","legendary"],
  ["Pter","ผลปีศาจ",0.04,"assets/products/fruit/Pter.png","mythical"],
  ["Quake","ผลปีศาจ",0.1,"assets/products/fruit/Quake.png","epic"],
  ["Rubber","ผลปีศาจ",0.14285714285714285,"assets/products/fruit/Rubber.png","rare"],
  ["Rumble","ผลปีศาจ",0.1,"assets/products/fruit/Rumble.png","epic"],
  ["Snow","ผลปีศาจ",0.1,"assets/products/fruit/Snow.png","epic"],
  ["Spino","ผลปีศาจ",0.06666666666666667,"assets/products/fruit/Spino.png","rare"],
  ["Spirit","ผลปีศาจ",0.1,"assets/products/fruit/Spirit.png","epic"],
  ["Toy","ผลปีศาจ",0.06666666666666667,"assets/products/fruit/Toy.png","legendary"],
  ["Venom","ผลปีศาจ",0.06666666666666667,"assets/products/fruit/Venom.png","rare"],
];

function buildDefaultProducts() {
  return RAW_CATALOG.map(([name, category, rate, image, rarity], i) => {
    const stock = Math.max(3, Math.min(300, Math.round(rate * 15) + 5));
    return {
      id: "p_" + Date.now().toString(36) + "_" + i,
      name, category,
      source: "catalog",
      catalogId: name,
      tradeability: CRAFT_ONLY_CATALOG_ITEMS.includes(name) ? "craft-only" : "tradable",
      image: image || null,
      rarity: rarity || "none",
      stock, sold: 0, crafted: 0,
      unitsPerBaht: rate,
      description: "",
      createdAt: Date.now() - (RAW_CATALOG.length - i) * 1000,
      restockHistory: [],
    };
  });
}

function defaultState({ emptyWorkspace = false } = {}) {
  return {
    schemaVersion: STATE_SCHEMA_VERSION,
    products: emptyWorkspace ? [] : buildDefaultProducts(),
    farmServices: [],
    farmOrders: [],
    orders: [],
    upgradeOrders: [],
    dailyChecklist: {},
    cart: [],
    activityLog: [],
    sales: [],
    settings: { stockAlert: 5, categories: Object.keys(CATEGORY_ICONS).filter(c=>c!=="อื่นๆ") },
    recipes: RECIPES.map(recipe => ({ ...recipe, ingredients: recipe.ingredients.map(item => [...item]) })),
  };
}
