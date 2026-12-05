# R05-02B — API محل بستری
پایه /Identity/HemoMasterData، همان JWT و grant صریح. Kind: Ward/Room/Bed (ثابت). همه POST. 
- CareLocationList: kind,search?,parentGuid?,active?,pageNumber,pageSize؛ داده guid,name,parentGuid,parentName,active,selectable,version. ParentGuid بخش در اتاق و اتاق در تخت؛ برای بخش ممنوع.
- CareLocationCreate: kind,name,parentGuid? (برای اتاق/تخت الزامی)، پاسخ GUID. فقط والد فعال در مرکز؛ نام/شماره یکتا در محدوده؛ Active=true.
- CareLocationEdit: kind,guid,name,active,version؛ پاسخ 204. والد/مرکز immutable؛ فعال‌سازی نیاز به والد فعال دارد؛ بدون حذف.
- CareBedLookup: search?,wardGuid?,roomGuid?,pageNumber,pageSize؛ فقط تخت با هر سه سطح فعال در مرکز جاری، داده bedGuid,bedNumber,roomGuid,roomName,wardGuid,ward. جستجو بر اساس هر سه نام/شماره.
- Capabilities: careLocationList/Create/Edit و careBedLookup افزوده شد؛ AdmissionCapabilities.careBedLookup اختیاری. پذیرش create/update bedGuid اختیاری؛ نام بخش و شماره تخت از مرجع resolve و snapshot می‌شوند، roomName فقط خروجی است. اگر شناسه موجود تغییر نکند snapshot قدیمی محفوظ؛ در PUT قدیمی تغییر متن پیوند و RoomName را پاک می‌کند. هنوز history اختصاصی و provision/UI/seed باقی است؛ بدون قاعده اشغال یا backfill. تست و نتیجه CI تا این لحظه pending.

## تاریخچه محل بستری
GET /Identity/PatientAdmission/{guid}/LocationHistory?pageNumber=1&pageSize=20، نیازمند مجوز endpoint و detail همان پرونده، در مرکز جاری. پاسخ PaginatedList<AdmissionLocationEventView> (guid,action,previousBedGuid,previousWard,previousRoomName,previousBedNumber,bedGuid,ward,roomName,bedNumber,actorUserGuid,actorRoleGuid,occurredAt). AdmissionCapabilities.locationHistory اختیاری؛ Initial ثبت جدید، Changed تغییر واقعی، هیچ رویداد تکراری برای تغییر صرفاً یادداشت یا حفظ snapshot. پرونده قبل از R05 تاریخچه گذشته ساختگی ندارد؛ اولین تغییر پس از migration snapshot قبل/بعد را ثبت می‌کند. ثبت رویداد و پذیرش در یک SaveChanges، بدون Endpoint ایجاد/ویرایش/حذف مستقیم تاریخچه. ثبت محل به معنی انتقال فیزیکی یا اشغال تخت نیست. Production provisioning هنوز باقی است.

## Provision آموزشی R05-02C
علاوه بر تنظیمات HEMO Development و رمز مدیر اطلاعات پایه، HemoSeed__IncludeCareLocations=true را تنظیم کنید. این فلگ IncludeMasterData را نیز فعال می‌کند. یک بخش آموزشی R05، اتاق آموزشی ۱ و R05-B01/R05-B02 ساخته می‌شوند. حساب جدیدی لازم نیست. مدیر اطلاعات پایه: /hemo/master-data/care-locations؛ پذیرش/مسئول: lookup و LocationHistory؛ بیننده: فقط LocationHistory با مجوز detail. در تولید APIهای جدید و مسیر تاریخچه با الگوی {guid:guid} از OpenAPI و grant مستقیم به نقش‌های مصوب ثبت شوند؛ seed آموزشی اجرا نشود. انتخاب تخت به معنای خالی بودن آن نیست.
