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
