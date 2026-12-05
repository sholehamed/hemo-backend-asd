# R05 — مدیریت اطلاعات پایه HEMO و حفظ سازگاری گردش‌ها
مبنا: Backend main 1db5d4b8107e4b826294a9999a4bb7d42ab959e8؛ Frontend main afa37b3194431d80d50a0f9ff8bd87e553ad133c (PRهای 38 و 39 ادغام شدند).
وضعیت: برنامه اجرایی پیش از تغییر کد. نتیجه تست R05 هنوز NOT_RUN است.

## منابع و اولویت
- [تصمیم الزام‌آور مالک](../HEMO_ASD_SCOPE_OVERRIDE_FA.md): Identity، CORS، pipeline، middleware، ConnectionString و Seed مشترک خارج از محدوده.
- [راهبرد توسعه](../HEMO_ASD_DEVELOPMENT_GUIDE_FA.md)، [مدل/روند مرجع](../reference/HEMO_WORKFLOWS_AND_DATA_MODEL_FA.md)، [پذیرش](../admission/API_FA.md)، [درخواست خون](../blood-requests/API_FA.md)، [بانک](../blood-bank/API_FA.md)، [تزریق](../transfusion/API_FA.md)، [هموویژیلانس](../hemovigilance/API_FA.md)، [کیفیت](../quality/API_FA.md)، [دروازه پذیرش](R03_FINAL_HANDOVER_FA.md).
- سند Raw/مدل قدیمی مرجع کشف نیاز است، نه مجوز تغییر قواعد بالینی. تطابق با سورس ASD مقدم است.

## ممیزی منبع داده و مسیر مدیریت (مرحله اول)
| گروه | منبع فعلی | تصمیم |
|---|---|---|
| OrgLocation, OrgLocationType, User, Role, UserRole, RoleAccess, Menu, Api, MenuApi, SubSystem | زیرساخت شرکت | استفاده مجدد؛ بدون بازنویسی Identity |
| HemoEquipment, HemoFacilityProfile | CRUD/عملیات کیفیت | حفظ؛ اتصال مرجع در مرحله بعد |
| Patient, PatientAdmission, PatientAdmissionReview | پذیرش/اصلاح/بررسی | حفظ و توسعه افزایشی |
| BloodRequest, BloodRequestItem, RequestClinicalData, RequestApproval | درخواست و تصمیم | حفظ ثبت مسئول واقعی و snapshot تصمیم |
| BankBloodUnit, BankCompatibilityTest, BankTemperatureLog, BankUnitEvent | دریافت، آزمایش، دما و رویداد | بدون CRUD مستقیم تاریخچه |
| BloodTransfer, BloodTransferEvent, BloodTransferVital | تحویل/تزریق/پایش | بدون تغییر transition |
| HemoReaction, HemoReactionEvent, HemoCapa, HemoReport | واکنش/RCA/CAPA/آرشیو | بدون بازنویسی رویداد یا snapshot |
| HemoEquipmentEvent, HemoEquipmentIncident, HemoQualityRecord, HemoQualityLine, HemoQualityEvent, HemoFacilityProfileEvent | کیفیت/تجهیزات | مدیریت از فرم مالک؛ لاگ تغییرناپذیر |
| Physician, Ward, BedNumber, Insurance در پذیرش | رشته آزاد | شناسه اختیاری و snapshot؛ بدون تطبیق حدسی |
| Ward در HemoEquipment/HemoQualityRecord، گزارش‌های بخش | رشته آزاد | بررسی وابستگی در R05-02؛ حفظ گزارش‌های قدیم |
| EquipmentCode در BankBloodUnit/BankTemperatureLog | کد رشته‌ای | اتصال تدریجی به تجهیز موجود؛ بدون تغییر خودکار قواعد قرنطینه |
| ProductCode, BloodGroup, AdmissionType, diagnosis/severity/status/action | کدهای ثابت اعتبارسنجی/گردش | catalog بالینی فقط تحت سیاست مصوب؛ نه CRUD آزاد وضعیت |
| منابع تأمین، بیمه، انواع تجهیز، شیفت، معرف QC، قالب ممیزی | رشته/کد/JSON | اولویت‌بندی اطلاعات قابل مدیریت مرکز؛ نیازمند تأیید دامنه |
| سایر جداول Identity/تیکت/فروش/OTP/SSO | زیرساخت مشترک | خارج از تغییر؛ ممیزی UI مستقل در صورت نیاز |

## مراحل و Gate
1. R05-01A: پروفایل پزشک متعلق به User و OrgLocation؛ شماره نظام پزشکی و تخصص اختیاری، فعال/غیرفعال، rowversion، FK Restrict؛ پیوند اختیاری پذیرش و قرارداد قدیمی. بدون تطبیق نام یا شماره پزشکی تاریخی. Query/Command، مجوز، ثبت مدیریت و انتخاب پزشک در ادامه همین slice.
2. R05-01B: صفحات مدیریت/انتخاب پزشک، Seed مستقل آموزشی، manifest/منو/مجوز، اتصال UI پذیرش با حفظ fallback قدیمی، تست end-to-end و راهنمای کاربر. شماره نظام پزشکی تصمیم پزشک تا تکمیل قرارداد و تأیید سیاست موجود unchanged.
3. R05-02: بخش/اتاق/تخت در محدوده مرکز، یکتایی و سلسله‌مراتب، CRUD و deactivate، migration additive، snapshot و فیلترهای قدیمی؛ عدم تغییر مفهوم OrgLocation یا Department تیکت.
4. R05-03: بیمه، منابع تأمین و اتصال شناسنامه تجهیزات؛ بدون تغییر الگوریتم تخصیص/قرنطینه.
5. R05-04: ارزیابی catalogهای بالینی/کیفیت و فقط موارد مجاز؛ تفکیک کدهای ثابت گردش از مرجع قابل مدیریت، تطبیق داده‌های قدیمی به صورت صریح و قابل ممیزی.
6. R05-05: UAT مجزا، SQL migration از نسخه R04، همه CI و تست مرورگر نقش‌ها، گزارش مقایسه، rollback، راهنمای نصب/مدیر/کاربر.

## قواعد سازگاری
- ابتدا Expand: جدول و FK nullable، داده‌های فعلی دست‌نخورده، migration هیچ UPDATE/DELETE روی پرونده قدیمی ندارد. هیچ seed پزشکی واقعی یا تطبیق خودکار نام ایجاد نمی‌شود.
- پزشک هویت جدید نیست. پروفایل حرفه‌ای مرکز به User موجود متصل است؛ ثبت پروفایل به معنی اعطای نقش نیست. نام نقش معیار صلاحیت نیست؛ نقش/assignment معتبر همان مرکز و grant صریح Decide کنترل می‌شود. حساب قفل/منقضی/حذف/مسدود یا پروفایل غیرفعال برای انتخاب جدید مجاز نیست.
- Physician متن سابقه باقی می‌ماند؛ در انتخاب جدید سرور نام را از User می‌سازد. درخواست قدیمی بدون شناسه همچنان کار می‌کند. در ویرایش قدیمی اگر متن پزشک عوض نشود پیوند قبلی حفظ و اگر تغییر کند پیوند پاک می‌شود تا ارجاع غلط باقی نماند. عدم بازنویسی نام تاریخی با تغییر پروفایل. تغییر مشخصات پذیرش همان invalidation/rowversion فعلی را دارد.
- هیچ تغییری در مجوز پزشک برای تصمیم/رد/بازگشت، مالکیت درخواست، چک‌لیست، تخصیص، تزریق، واکنش، ترخیص یا گزارش موجود بدون تست مجزا.
- اضافه شدن نقش مدیریت داده پایه از طریق مکانیزم موجود Api/MenuApi/RoleAccess؛ production provisioning مستقل و مصوب، demo فقط Development. نسخه قدیم front روی backend افزایشی کار می‌کند؛ front جدید فقط پس از backend سازگار.
- حذف فیزیکی پروفایل/مرجع ممنوع؛ غیرفعال کردن مانع انتخاب جدید نه خواندن تاریخچه. پزشک مرتبط با پذیرش، پزشک ثبت‌کننده تصمیم و شاهد سه مفهوم مستقل‌اند؛ هیچ محدودیت جدیدی بر پزشک تصمیم‌گیر بر اساس پزشک معالج اعمال نمی‌شود.
- rollout: backup/restore و SQL واقعی ایزوله، ثبت SHA دو repo، کنترل migration pending changes، تست همه گردش‌های قبلی، UAT. rollback اول UI؛ downgrade schema فقط با backup و تأیید مالک پس از بررسی داده‌های جدید.

## Worklog R05-01A
- c85658de: سند و طرح قبل از تغییر کد؛ 06078da9: مدل/EF/Migration و پذیرش سازگار؛ f0cddcbe: API و کنترل دسترسی صریح و صفحه‌بندی.
- پروفایل در سطح مرکز/کاربر است، شماره نظام پزشکی یکتا در همان مرکز و Specialty فعلاً متن اختیاری. FK مرکب از پذیرش مانع ارجاع به پروفایل مرکز دیگر می‌شود؛ بدون تغییر User یا Role. شماره مجوز حرفه‌ای صرفاً داده ثبت‌شده است و اعتبار حرفه‌ای خارجی را اثبات نمی‌کند.
- آزمون مدل و SQL lifecycle به سناریوهای جدید پیوند، مجوز صریح، مرکز دیگر، غیرفعال، نسخه قدیمی و کلاینت قدیمی توسعه یافتند. اجرای CI و migration هنوز NOT_RUN در لحظه ثبت. Seed و UI و تست HTTP جدید مرحله بعد؛ R05 هنوز قابل تحویل/ادغام نیست.

### اصلاح CI روی 9233ca15
- مرورگر R03 (46497385011) سبز، تست‌های غیر SQL 122/122 و SQL 19/20. شکست در AdmissionWorkflowTests هنگام PhysicianCandidates: EF Core نمی‌توانست Distinct و OrderBy روی positional record DTO را ترجمه کند. projection هر سه فهرست به scalar anonymous type تغییر یافت؛ فیلتر مرکز، grant، جستجو، Distinct، شمارش و صفحه‌بندی همچنان SQL هستند و فقط ردیف‌های همان صفحه پس از materialization به DTO تبدیل می‌شوند. تست شکست‌خورده حفظ شد؛ تست‌های جستجو و صفحه‌بندی نیز افزوده شدند. نتیجه CI جدید هنوز NOT_RUN است.

## R05-01B / Seed
- CI 1cb362e0: هر دو Workflow سبز (46498311502 و 46498311648). R05-01A پذیرفته در شاخه، نه main.
- opt-in مستقل HemoSeed:IncludeMasterData فقط در مسیر آموزشی HEMO. حساب جدید MasterDataManager فقط ۶ مجوز این ماژول دارد و به پذیرش/تصمیم بالینی دسترسی جدید نمی‌گیرد. پذیرش و مسئول پذیرش فقط Capabilities و Lookup دریافت می‌کنند. HemoLoginContext اختصاصی HEMO یک مسیر مدیریت جدید می‌شناسد؛ Identity مشترک دست‌نخورده. پروفایل ساختگی پزشک موجود hemo.doctor، بدون بازنویسی یا فعال‌سازی مجدد در seed تکراری. تست SQL مستقل شامل idempotency و حفظ grantهای قدیمی. UI و CI جدید هنوز تکمیل/تأیید نشده.

### R05-01B: دروازه HTTP
- e1b3fdc2 backend و a2462cf6 frontend هر چهار CI سبز. برای تکمیل پذیرش، harness واقعی HTTP اکنون ۱۴۳ endpoint نام‌دار HEMO و ۱۶ حساب opt-in را پوشش می‌دهد. سناریوی R05 بعد از گردش کامل بالینی قبلی اجرا می‌شود: منع دسترسی مدیر آمار/بیننده، token نامعتبر، grant مدیریت بدون دسترسی بیمار، ثبت/ویرایش نسخه، غیرفعال/فعال مجدد، lookup، پذیرش با GUID و snapshot تاریخی. حساب مدیر اطلاعات پایه به نشست‌های مرورگر مصنوعی افزوده شد؛ تست مرورگر جدید در PR فرانت. CI جدید هنوز تأیید نشده.

## R05-02A — سلسله‌مراتب محل بستری (تصمیم طراحی پیش از تغییر رفتار)
- CI زوج R05-01B: backend 29f868fc (46502492675،46502492736)، frontend 5fb23b65 (46502665784،46502665726)، هر چهار سبز. اتصال شماره نظام به تصمیم بالینی هنوز مستقل و باز است.
- سند مرجع Facility → Department → Bed و ثبت تاریخچه تخصیص را لازم می‌داند. در ASD، OrgLocation ساختار مرکز فعلی است و Department شرکت برای تیکت است. HemoWard → HemoRoom → HemoBed به‌صورت مستقل اضافه می‌شود؛ اتاق به درخواست مالک در طرح R05 لحاظ شده است. هر سه مرکز، نام/شماره، Active و rowversion دارند؛ نام بخش در مرکز، نام اتاق در بخش و شماره تخت در اتاق یکتا است. شماره تخت می‌تواند در اتاق دیگر تکرار شود؛ RoomName snapshot اختیاری برای رفع ابهام در پذیرش جدید است.
- FK مرکب مرکز/شناسه در تمام سطوح، حذف Restrict. تغییر والد/مرکز مجاز نخواهد بود. غیرفعال‌سازی والد به معنی عدم انتخاب فرزند در آینده است و تاریخچه را حذف نمی‌کند. تنها یک BedGUID اختیاری در پذیرش کافی است؛ بخش و اتاق از سلسله‌مراتب ثابت قابل کشف هستند. Ward/BedNumber و RoomName برای snapshot تاریخی باقی می‌مانند. هیچ backfill بر اساس متن یا قاعده اشغال تخت (بدون تعریف دقیق ترخیص/HIS) اعمال نمی‌شود.
- R05-02A صرفاً schema افزایشی + تست مدل/SQL و nullable FK؛ هیچ Endpoint، DTO، Seed، فرم یا رفتار گردش بالینی تغییر نمی‌کند. R05-02B مدیریت scoped، lookup، ثبت تاریخچه تغییر محل، resolve سروری snapshot و سازگاری ویرایش کلاینت قدیمی؛ R05-02C UI/seed/HTTP و browser. برای تخصیص همزمان و اشغال تخت سیاست مالک لازم است؛ فعلاً مدیریت کاتالوگ است نه Bed Management عملیاتی. نتیجه CI جدید هنوز NOT_RUN.

## R05-02B / API و پذیرش
- 296b3f0e هر دو CI (46503986154،46503986336) سبز. چهار API scoped افزوده شدند؛ List/Create/Edit برای مدیریت سلسله‌مراتب، CareBedLookup برای انتخاب تخت با هر سه سطح فعال. تمام صفحه‌بندی/فیلتر SQL؛ والد immutable، یکتایی و rowversion؛ غیرفعال‌سازی والد بدون تغییر فیزیکی فرزندان. API جدید نیاز به provision صریح دارد؛ مجوزهای قبلی unchanged.
- پذیرش BedGuid اختیاری و خروجی RoomName؛ انتخاب جدید نیازمند مجوز lookup و resolve سمت سرور در مرکز جاری. ارسال همان شناسه یا همان متن تاریخی توسط کلاینت قدیمی پیوند را حفظ می‌کند؛ تغییر متن قدیمی بدون شناسه، پیوند و snapshot اتاق را پاک می‌کند. گزارش‌ها و clearance بدون تغییر. هنوز ثبت تاریخچه جداگانه تغییر محل (R05-02B تکمیلی)، UI و Seed (R05-02C) باقی است؛ اشغال تخت یا انتقال بالینی جدید اعمال نشده. تست SQL مستقیم افزوده شد؛ CI جدید هنوز NOT_RUN.

## R05-02B تکمیلی — تاریخچه محل بستری
- CI 3e7ae288 (46506465513،46506465787) هر دو سبز. جدول مستقل PatientAdmissionLocationEvent، migration افزایشی و query صفحه‌بندی شده اضافه شدند. initial فقط پذیرش‌های جدید، changed فقط تغییر واقعی BedGUID/Ward/RoomName/BedNumber؛ snapshot قبل و بعد، actor user/role و UTC. ثبت در همان SaveChanges و تراکنش پذیرش؛ در تعارض نسخه یا عدم موفقیت ذخیره رویداد جدید ثبت نمی‌شود. اطلاعات تاریخی بدون FK به تخت (snapshot) باقی می‌ماند؛ FK Restrict فقط پرونده. هیچ داده فرضی برای پذیرش‌های قبلی، هیچ تغییر به Reviews یا clearance. نمایش history نیازمند مجوز detail و endpoint تاریخچه و محدوده مرکز است. این رویداد ثبت تغییر محل است، نه تأیید جابه‌جایی فیزیکی یا اشغال تخت. UI/seed و تست HTTP مربوطه بعد از CI. تست مستقیم SQL و schema افزوده شد؛ CI جدید هنوز NOT_RUN.

### اصلاح CI تاریخچه محل بستری
- 070689c3: هر دو Workflow در کامپایل پروژه تست با CS0246 شکست خوردند؛ namespace Application.Core.PatientAdmission_core در AdmissionWorkflowTests.cs وارد نشده بود. using لازم افزوده شد؛ منطق عملیاتی، migration، assertionها و کنترل دسترسی تغییر نکردند. تست‌های نسخه اصلاحی هنوز تأیید نشده‌اند.

## R05-02C / Provision و Seed
- 23e43873 هر دو CI سبز (47360359559،47360359671). فلگ مستقل IncludeCareLocations (ضمنی IncludeMasterData) فقط Development؛ مدیر موجود یک منوی خصوصی جدید با grantهای صریح List/Create/Edit/Capabilities دریافت می‌کند. پذیرش و مسئول پذیرش فقط lookup و تاریخچه؛ viewer فقط history با detail. منوهای داخلی جدا؛ ۶۲ مسیر R02 بدون تغییر. داده آموزشی یک بخش، یک اتاق، دو تخت بدون ایجاد پذیرش؛ اجرای دوباره بر اساس ConvertID و حفظ نام/Active تغییر یافته؛ هیچ reset مجوز قدیمی. تست seed و HTTP اضافه؛ CI جدید pending.

## R05-03A — ساختار افزایشی بیمه، تأمین و تجهیز
- R05-02C: backend 2225c554 (47361607161،47361607079) و frontend 184666a4 (47363138037،47363137963) هر چهار سبز. R05-03 با بررسی مدل واقعی ASD، BankCommands، EquipmentCommands و سند مرجع بخش‌های ۵.6 و ۵.12 آغاز شد. Supplier در مرجع با سفارش و رسید جداست؛ این مرحله فقط کاتالوگ منبع تأمین موجود است، نه پیاده‌سازی StockOrder/Receipt یا قواعد بالینی جدید.
- HemoInsurance (Name 100) و HemoSupplySource (Name 200) در سطح OrgLocation، نام یکتا، Active/rowversion و Auditing. PatientAdmission.InsuranceGUID و BankBloodUnit.SupplySourceGUID اختیاری؛ متن سابقه حفظ می‌شود. از HemoEquipment موجود استفاده می‌شود، نه جدول تجهیز جدید؛ BankBloodUnit و BankTemperatureLog دارای EquipmentGUID nullable و FK مرکب مرکز/شناسه. کد تجهیز کماکان مبنای interlock، ثبت دما، قرنطینه، و کنترل آرشیو است. هیچ backfill حدسی یا تغییر جریان عملیاتی، status، code یا Seed انجام نشده است. SQL migration فقط اضافه کردن جداول و FK/index/alternate key؛ حذف Restrict. R05-03B: APIهای کاتالوگ، resolve و snapshot، lookup مستقل برای ثبت دما/دریافت؛ بررسی سیاست انتخاب تجهیز Hold/Archived بدون تضعیف interlock و ثبت دمای نامطلوب. R05-03C: UI، provision/seed، تست HTTP و مرورگر. Migration/model regression افزوده شد؛ CI جدید هنوز NOT_RUN.

### اصلاح CI R05-03A
- ae4b0a53: هر دو CI (47365034634 و 47365034776) در ساخت TargetModel/Snapshot شکست خوردند؛ HasPrincipalKey مرکب برای HemoEquipment پیش از تعریف propertyهای آن در snapshot ماژولار اجرا می‌شد و EF Core نمی‌توانست نوع OrgLocationGUID را در entity مبتنی بر Dictionary تشخیص دهد. بلوک تعریف HemoEquipment (با alternate key) بدون تغییر محتوا پیش از BankBloodUnit در هر دو فایل Snapshot و Designer همان migration منتقل شد. DDL، entity/config، منطق عملیاتی و همه تست‌ها دست‌نخورده هستند. ترتیب وابستگی در هر دو فایل به‌صورت ایستا کنترل شد؛ نتیجه CI اصلاحی هنوز NOT_RUN.

## R05-03B — کاتالوگ و اتصال عملیاتی
- c3a78db8 هر دو CI سبز (47369573905،47369573873). شش API با grant صریح: ReferenceCatalogList/Create/Edit (Kind Insurance/SupplySource)، InsuranceLookup، SupplySourceLookup، BankEquipmentLookup (Purpose Receive/Temperature). فهرست SQL scoped، نام یکتا، rowversion، بدون حذف. lookup منبع تأمین و تجهیز علاوه بر grant مستقل به مجوز عملیات بانک نیاز دارد. بیمه و منبع تأمین فعال resolve می‌شوند، نام/کد دریافتی کلاینت مرجع نیست. پذیرش قدیمی و snapshot سابق محفوظ؛ تغییر متن بیمه بدون شناسه پیوند را پاک می‌کند. EquipmentGUID در Receive و Temperature اختیاری؛ در Receive تجهیز ثبت‌شده حتماً CanOperate و interlock قبلی؛ در Temperature حتی Hold/Archived قابل ثبت شواهد است، بدون تغییر وضعیت آرشیوشده یا آزادسازی؛ quarantine و گروه‌بندی کد unchanged. Quality EquipmentTemperature که از قبل GUID تجهیز دارد آن را در log ثبت می‌کند. بدون backfill و بدون تغییر بالینی. تست SQL مستقیم پذیرش و بانک و شمارش endpoint افزوده شد؛ CI جدید pending. R05-03C: Seed/UI/HTTP و browser.

### اصلاح CI R05-03B
- 0d7d94bf: هر دو CI (47372732768 و 47372732987) در کامپایل Application با CS0854 در EquipmentQueries.cs:33 شکست خوردند. Projection قبلی TemperatureView در Expression Tree آرگومان اختیاری تازه EquipmentGuid را ارسال نمی‌کرد؛ مقدار واقعی x.EquipmentGUID صریحاً اضافه شد، نه null ثابت. فیلترها و منطق عملیاتی و تست‌ها دست‌نخورده هستند. نتیجه CI جدید هنوز NOT_RUN.

### اصلاح Fixture در CI SQL مرحله R05-03B
- 1e891698: مرورگر (47374945214) سبز، admission CI (47374945217) در BloodBankSqlWorkflowTests به علت IX_RoleAccess_Gkey تکراری (78) شکست خورد. RoleAccess.OnAdd از MAX ثبت‌شده در DB کلید می‌سازد؛ دو grant fixture در یک SaveChanges کلید یکسان گرفته‌اند. همان الگوی seed موجود (SaveChanges جداگانه برای هر grant) در تست اعمال شد و ثبت هر دو grant نیز assert شد. زیرساخت شرکت، قید یکتایی و تمام assertionهای عملیاتی بدون تغییر. CI اصلاحی هنوز تأیید نشده.

## R05-03C — Seed و provision
- 8a74279b هر دو CI (47376731607،47376731641) سبز. فلگ مستقل HemoSeed:IncludeReferenceCatalogs ضمن فعال کردن مدیر اطلاعات پایه، یک بیمه و یک منبع تأمین آموزشی با ConvertID پایدار ایجاد می‌کند؛ مقدار و Active موجود بازنویسی نمی‌شود. نقش پذیرش/مسئول فقط insurance lookup، نقش بانک/مسئول فقط supply/equipment lookup در صورت فعال بودن بانک؛ مدیر همان حساب فقط CRUD کاتالوگ. شناسنامه تجهیزات از seed قبلی کیفیت استفاده می‌شود، تجهیز عملیاتی جدید بدون فرآیند کیفیت ایجاد نمی‌شود. تست opt-in/idempotency و HTTP اضافه؛ CI جدید pending.
