# R05-01A — API پروفایل پزشک و پیوند پذیرش
پایه: /Identity/HemoMasterData، Bearer + UserRole + TokenKey معتبر مثل HEMO موجود. هر POST مجوز صریح Api/RoleAccess/MenuApi همان عملیات لازم دارد؛ تغییر نقش/مرکز یا SuperAdmin فاقد grant به تنهایی دسترسی نمی‌دهد. Capabilities تنها مجوزهای نقش جاری را گزارش می‌دهد؛ دسترسی gateway نیز باید provision شود.
| Method/Path | Request | Response |
|---|---|---|
| GET Capabilities | - | dictionary physicianList/Candidates/Lookup/Create/Edit |
| POST PhysicianList | search?, active?, pageNumber=1,pageSize=20 | PaginatedList<PhysicianProfileRow>؛ فعال و غیرفعال |
| POST PhysicianCandidates | search?,pageNumber,pageSize | PaginatedList<{userGuid,name}>؛ فقط کاربر دارای مجوز صریح Decide در همین مرکز بدون پروفایل |
| POST PhysicianLookup | search?,pageNumber,pageSize | PaginatedList<{userGuid,name,medicalCouncilNumber,specialty}>؛ فقط فعال/واجد شرایط |
| POST PhysicianCreate | userGuid,medicalCouncilNumber,specialty? | GUID پروفایل؛ Active=true |
| POST PhysicianEdit | guid,medicalCouncilNumber,specialty?,active,version | 204 |
شماره نظام پزشکی از لحاظ خالی/طول/یکتایی مرکز کنترل و ارقام فارسی/عربی و فاصله نرمال می‌شوند؛ صحت حرفه‌ای توسط مدیر مجاز مستند شود. تخصص متن اختیاری تا تصمیم درباره catalog. تغییر UserGUID/OrgLocationGUID و حذف وجود ندارد؛ شماره و پروفایل یکتا حتی غیرفعال. Rowversion هشت بایت، خطای نسخه قدیمی و تکرار. حساب حذف‌شده در فهرست مدیریت با عنوان عدم دسترسی دیده می‌شود؛ هیچ password/کد ملی/موبایل برنمی‌گردد.
## پذیرش
POST/PUT قبلی /Identity/PatientAdmission اکنون physicianUserGuid اختیاری می‌پذیرند؛ در پاسخ AdmissionView نیز اضافه شده. عدم ارسال شناسه و physician متنی مانند قبل. انتخاب شناسه جدید فقط پروفایل فعال و UserRole دارای Decide صریح در مرکز جاری؛ نام از User و حداکثر ۱۰۰ کاراکتر. FK ترکیبی مرکز/کاربر حتی در SQL مانع پیوند بین مراکز است. در PUT اگر شناسه همان شناسه قبلی باشد snapshot قبلی حفظ می‌شود (حتی غیرفعال)، اگر شناسه ارسال نشود و نام تغییر کند لینک پاک می‌شود؛ در سایر موارد لینک قبلی حفظ. کلید جدید nullable و Migration افزایشی است. هیچ backfill خودکار یا تغییر به داده‌های قدیمی وجود ندارد. منطق نسخه و invalidation آمادگی ترخیص قبلی حفظ شده. هیچ تغییری در RequestApproval/Transition و شماره پزشکی ثبت‌شده در تصمیم پزشک تا R05-01B اعمال نشده.
## وضعیت و Provision
R05-01A هنوز Draft و NOT_RUN تا CI. منو/Seed آموزشی/فرانت و provisioning تولیدی در R05-01B؛ تا آن مرحله API جدید نباید در محیط واقعی فعال شود. نسخه قبلی فرانت همچنان کار می‌کند. مسیرهای جدید در قرارداد R02 ۶۲ مسیر وارد نشده‌اند تا مجوز/منو همزمان تکمیل شوند.

## Provision R05-01B
در محیط Development با DB آزمایشی، علاوه بر HemoSeed__Enabled=true و HemoSeed__IncludeR02Pages=true، HemoSeed__IncludeMasterData=true و رمز جدید یکتای HemoSeed__Passwords__MasterDataManager (۱۶ تا ۲۵۶ کاراکتر) را تعریف کنید. حساب hemo.masterdata.manager فقط مدیریت پزشکان، حساب‌های hemo.admission و hemo.supervisor فقط انتخاب پزشک. نمونه hemo.doctor با شماره DEMO-R05-DOCTOR کاملاً مصنوعی است. Seed قبلی بدون فلگ R05 تغییری ندارد و داده قبلی/رمز/پروفایل غیرفعال را بازنویسی نمی‌کند. در Production مدیر مجاز APIهای جدول را از OpenAPI ثبت، منوی خصوصی /hemo/master-data/physicians را ایجاد و صرفاً grant مستقیم هر عملیات به نقش مدیریت اختصاص دهد؛ Capabilities و PhysicianLookup برای نقش پذیرش دارای create/update از منوی داخلی جدا، بدون grant کل منو. نقش HEMO اختصاصی جدید با مسیر مدیریت در HemoLoginContext شناسایی می‌شود؛ ساخت حساب و انتساب نقش از UI موجود شرکت. شماره‌های حرفه‌ای واقعی باید به‌طور مستقل اعتبارسنجی شوند.

پاسخ GET /Identity/PatientAdmission/Capabilities نیز physicianLookup اختیاری دارد؛ کلاینت فقط با true آن انتخابگر را نمایش می‌دهد، بدون فراخوانی اضافی یا تغییر قرارداد سایر مجوزها. Lookup خود مستقل از مجوز UI، grant صریح و مرکز جاری را کنترل می‌کند. فرانت جدید در صورت فقدان فیلد، همان فرم R04 را نشان می‌دهد.

## بازبینی نهایی R05-05
ثبت یا تغییر پیوند PhysicianUserGuid علاوه بر مجوز ثبت/ویرایش پذیرش، نیازمند grant صریح POST /Identity/HemoMasterData/PhysicianLookup است. ارسال مستقیم GUID جایگزین مجوز نیست. حفظ شناسه و snapshot قبلی و ورود متن legacy همچنان مطابق قرارداد پیشین مجاز است. تست SQL منع ثبت/تغییر پیوند بدون Lookup و حفظ پیوند تاریخی افزوده شد؛ CI جدید هنوز تأیید نشده است.
