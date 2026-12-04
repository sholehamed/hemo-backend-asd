# R06 — نقش Admin و تجمیع مدیریت سامانه
مبنا: R05 backend 9fa2e9d0 و frontend e2f3b390؛ چهار CI سبز پیش از تغییر R06. این تغییر در PRهای باز #36 و #40 ادامه دارد.

## R06-01 — پیاده‌سازی
- نقش Admin با کلید مستقل HEMO-DEMO-ST02:Admin و حساب hemo.admin؛ نقش سیستمی Gkey=1 و نقش رزرو 2 دست‌نخورده هستند.
- فعال‌سازی در Seed آموزشی Development: HemoSeed__IncludeAdmin=true؛ رمز حساب جدید HemoSeed__Passwords__Admin از Secret Store، حداقل 16 کاراکتر. سایر فلگ‌های محیط دمو طبق راهنمای R05.
- در نصب تازه این فلگ، Admin جای MasterDataManager را برای مدیریت پزشک، بخش/اتاق/تخت، بیمه و منابع تأمین می‌گیرد. در ارتقای دمو، فقط 14 grant صریحِ متعلق به منوهای خصوصی Seed R05 از نقش قدیمی منتقل می‌شوند؛ حساب و رمز قبلی حذف یا بازنشانی نمی‌شود. نقش قدیمی دیگر از این مجوزها ورود/مدیریت ندارد. موارد سفارشی یا واگذاری فرزند و پکیج نیازمند بررسی دستی هستند و انتقال بی‌صدا انجام نمی‌شود.
- پس از ایجاد Admin، Seedهای بعدی آن را مالک اطلاعات پایه نگه می‌دارند؛ خاموش کردن فلگ rollback مجوز نیست. برای بازگرداندن مالکیت، تصمیم و اسکریپت مستقل لازم است.
- مجوزهای Lookup بالینی و تاریخچه برای نقش‌های قبلی بدون تغییر؛ Admin هیچ grant عملیاتی بالینی از این مرحله نمی‌گیرد.
- تست SQL انتقال، تکرار Seed و حفظ مجوزهای قبلی؛ HTTP و UI مرورگر با حساب Admin به جای مدیر قدیمی. نتیجه CI جدید هنوز تأیید نشده.

## R06-02 — ممیزی و انتقال صفحات اصلی تمپلیت (باقی‌مانده)
مسیرها باید از همین Angular routeها و BaseComponent/TreeBaseComponent/کامپوننت‌های موجود استفاده کنند. مسیر جدید موازی یا Identity جدید ایجاد نشود. صفحه به‌تنهایی مجوز API نیست.

| گروه | مسیر اصلی موجود | وابستگی |
|---|---|---|
| کاربران | /Identity/UserManagement/User ، /OrglocationUser | CreateUser، ChangeUser/:GUID، UserRole/:UserGuid، فرم‌های نقش کاربر، وضعیت حساب |
| نقش‌ها | /Identity/UserManagement/Role ، /OrglocationRole | CreateRole/:pguid، ChangeRole/:guid، فرم‌های OrglocationRole و درخت نقش |
| دسترسی‌ها | /Identity/UserManagement/Role/RoleAccess/:RoleGUID | CreateRoleAccess/:RoleGUID، کپی و حذف دسترسی، MenuApi |
| دسترسی سازمانی | /Identity/UserManagement/OrglocationRole/OrglocationRoleAccess/:RoleGUID | بسته سازمانی، MenuForAccess و UpdateAccessFromOrglocation |
| دعوت کاربر | /Identity/UserManagement/UserInvite | CreateUserInvite |
| منو | /Identity/SystemSetting/Menu | CreateMenu/:pguid، ChangeMenu/:guid، درخت و نمایش |
| API و ارتباط منو | /Identity/SystemSetting/Api ، /MenuApi | فهرست، نگاشت، تنظیمات و grant |
| زیرسیستم | /Identity/SystemSetting/SubSystem | CreateSubSystem، ChangeSubSystem/:guid |
| ساختار سازمان | /Identity/Organization/OrgLocation ، /OrgLocationType | فرم‌های ثبت/ویرایش و بسته سازمانی در صورت نیاز IAM |

مسیرهای نسبی هر سطر زیر prefix همان گروه هستند؛ مسیرهای پارامتری باید در DB با همان pattern گارد ثبت شوند، نه GUID واقعی. صفحات Profile و CurrentUserInvites عمومیِ کاربر باقی می‌مانند، نه انحصاری Admin. Ticket و Package تجاری در محدوده خودکار این مرحله نیستند.

## یافته‌های امنیتی پیش از اعطای IAM
- RoleService.RoleIsValid بر اساس Path و فرزند بودن نقش عمل می‌کند؛ نقش‌های HEMO قبلی هم‌سطح Admin هستند. تغییر سلسله‌مراتب بدون بررسی فرزندان و انتساب‌های سازمانی ممنوع؛ Gkey و GUID نقش‌های موجود نباید عوض شوند.
- CreateUserRoleCommand و UpdateUserRoleCommand اعتبارسنجی نقش مقصد را کامنت کرده‌اند. UpdateUserCommand، DeleteUserCommand، UserFindByIdQuery و UpdateRoleAccessCommand فاقد بررسی کافی محدوده هدف در خود handler هستند. دادن grant این عملیات به نقش جدید بدون کنترل سروری می‌تواند امکان دستکاری کاربران/نقش‌های دیگر را فراهم کند.
- Menu/Api/MenuApi/SubSystem و OrgLocationType متادیتای مشترک سامانه‌اند؛ افزودن دسترسی نوشتن بدون تفکیک محدوده یا مالکیت، روی زیرساخت و مجوز همه نقش‌ها اثر می‌گذارد.
- CreateRoleAccess در مدل فعلی نیازمند grant والد است. حق مدیریت/واگذاری مجوز بالینی باید از حق اجرای عملیات بالینی تفکیک شود؛ دادن تمام grantهای بالینی به Admin راه‌حل نیست.
- گارد فعلی Angular از CheckPagePermission استفاده می‌کند. کنترل صفحه و پنهان شدن منو جایگزین کنترل API و محدوده رکورد نیست.

## Gate مرحله بعد
ابتدا تست منع انتساب Gkey=1 و نقش مرکز دیگر، تغییر/حذف کاربر خارج از مرکز، تغییر مجوز هدف خارج از دامنه و دسترسی مستقیم API بدون grant؛ سپس افزودن guardهای محدود به مسیرهای IAM موردنیاز، تعیین مدل واگذاری و سلسله‌مراتب و provision دقیق Menu/MenuApi/RoleAccess؛ تست واقعی صفحات موجود، منع ورود سایر نقش‌ها، حفظ همه گردش‌ها و بررسی CI دو ریپو. هیچ grant سراسری IAM در R06-01 فعال نشده است. Production فقط provisioning مصوب و پس از پذیرش امنیتی.


## R06-02A — صفحات نقش و مدیریت دسترسی (پیاده‌سازی)
CI R06-01: backend 55e0bf47 (47413736955 و 47413736961)، frontend b336e925 (47413763723 و 47413763552)، هر چهار موفق.
- Seed نقش Admin پنج مسیر اصلی و فرعی صفحه نقش و دسترسی موجود را با Menu/MenuApi/RoleAccess خصوصی و grant صریح ثبت می‌کند. route جدید یا UI موازی ساخته نشده. منوی گروه «مدیریت کاربران و دسترسی‌ها» فعلاً صفحه نقش‌ها را دارد.
- همان RoleWithPagination، CreateRole، RoleAccessWithPagination و CreateRoleAccess به کار می‌روند. مدیر می‌تواند نقش‌های مرکز جاری را ببیند، بسازد، ویرایش یا حذف کند. Gkeyهای رزرو، خود Admin و مرکز دیگر از دامنه مدیریت خارج هستند. هیچ نقش موجود reparent نشده است.
- مجوز واگذاری از مجوز اجرای API تفکیک شده: Admin فقط می‌تواند نگاشت موجود و فعال MenuApi در کاتالوگ عملیات HEMO را به نقش مجاز بدهد؛ grant کلی ApiGUID=null، مسیرهای IAM، API عمومی و مسیر نامرتبط ممنوع. کپی تنها در دامنه دو نقش مجاز و grantهای صریح قابل واگذاری؛ حذف grant دارای فرزند ممنوع. فرم ویرایش مستقیم RoleAccess و دسترسی بسته سازمانی به Admin داده نشده‌اند.
- کنترل endpoint با session موجود، ExpireDate، TokenKey، انتساب جاری و RoleAccess صریح به Role، RoleAccess، Menu، MenuApi، User و UserRole اضافه شده؛ مسیرهای مشترک منوی کاربر، CheckPagePermission، انتخاب نقش و مسیرهای login/recovery/self-service حفظ شده‌اند. SuperAdmin اصلی مستثنا است. برای سایر نقش‌های غیر HEMO نیز APIهای مدیریتی محافظت‌شده به metadata/grant معتبر نیاز دارند؛ پذیرش محیط شرکت باید این سازگاری را بررسی کند.
- کنترل اعتبار نقش مقصد CreateUserRole و UpdateUserRole بازیابی شده؛ حساب دارای نقش رزرو/Admin یا انتساب مرکز دیگر از دستکاری حساب توسط غیر SuperAdmin محافظت می‌شود. هیچ grant جدیدی برای User/UserRole به Admin در این slice داده نشده است.
- تست SQL seed و کاتالوگ واگذاری، HTTP واقعی برای مدیریت نقش، منع دسترسی نقش پذیرش و grant مدیریتی/کلی، و مرورگر صفحه اصلی Role با Admin و منع Viewer اضافه شدند. CI زوج جدید هنوز تایید نشده.
- موجود بودن Grantهای قدیمی سازمان یا منوی تمپلیت در DB شرکت به معنای مجوز حذف خودکار آن‌ها نیست؛ Seed منوی عمومی یا ناسازگار را رد می‌کند و بازبینی provisioning محیط واقعی ضروری است.

## R06-02B — مرحله باقی‌مانده
صفحات کاربران، انتساب نقش، دعوت، سازمان، منو، API، ارتباط MenuApi و SubSystem هنوز به Admin واگذار نشده‌اند. CreateUser فعلی به شاهکار، نوع سازمان شخصی و نقش‌های نوع سازمان متکی است؛ پیش از فعال کردن آن باید قرارداد provision حساب HEMO و وابستگی‌های شرکت را بررسی کرد. نوشتن متادیتای مشترک نیز نیازمند محدوده صریح و تست عدم تغییر دسترسی نقش‌های بالینی است. UAT واقعی و Merge هنوز انجام نشده‌اند.


## R06-02A — اصلاح CI و سرویس‌های خارجی
در backend cbec5949 هر دو workflow 47416544118 و 47416544123 موفق شدند؛ frontend e0f4b442 در UI review 47416566332 در انتظار درخواست Role/BindPaging timeout شد. محیط HTTP ایزوله تمام مسیرهای /Identity را API فرض می‌کرد، در حالی که route واقعی Angular صفحه نقش‌ها نیز از همین prefix استفاده می‌کند. fallback فقط برای GET صفحه دقیق Role با Accept:text/html اجازه فایل index می‌دهد؛ API ناشناخته همچنان 404. در تست مرورگر انتظار پاسخ و navigation همزمان و با بررسی status انجام می‌شود. هیچ گارد یا تست منفی حذف نشده است.

### تنظیم سرویس‌های خارجی
```json
{
  "ExternalServices": {
    "Shahkar": { "Enabled": true },
    "Sabtahval": { "Enabled": true },
    "Sms": { "Enabled": true }
  }
}
```
پیش‌فرض هر سه true (رفتار قبلی). Override مستقل در appsettings.Development.json، Secret/config محیط یا env با کلیدهای ExternalServices__Shahkar__Enabled، ExternalServices__Sabtahval__Enabled و ExternalServices__Sms__Enabled.
- Shahkar=false: فقط CreateUser مدیریتی می‌تواند کنترل مالکیت موبایل را با تصمیم صریح config رد کند؛ هیچ تایید ساختگی MobileIsConfirm ثبت نمی‌شود. ثبت‌نام عمومی و تغییر موبایل در بازیابی رمز نیازمند استعلام واقعی‌اند. بازیابی روی موبایل موجود در صورت فعال بودن SMS مطابق مسیر قبلی است.
- Sabtahval=false: ثبت‌نام خودکار متوقف با پیام مشخص؛ ثبت اداری با اطلاعات ورودی همچنان وابسته به ثبت احوال نیست. اطلاعات هویتی جعلی ساخته نمی‌شود.
- Sms=false: بازیابی با OTP قبل از تغییر شماره یا ایجاد/مصرف OTP متوقف می‌شود؛ ورود عادی و تغییر رمز با رمز فعلی وابسته به SMS نیستند.
- خطای شبکه هنگام enabled نباید به bypass تبدیل شود؛ timeout 15 ثانیه و حذف retry بازگشتی نامحدود Shahkar. GoogleLogin قبلاً غیرفعال بوده و دست نخورده است. Gateway و کنترل‌های امنیتی داخلی تحت این flagها نیستند.
- تست‌های مستقل config بدون تماس شبکه ثبت شده‌اند. هیچ credential جدیدی در config وارد نشده؛ مدیریت کاربران Admin و آزمون محیط سرویس واقعی هنوز باقی مانده‌اند.
