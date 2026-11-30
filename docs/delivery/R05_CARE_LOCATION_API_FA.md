# R05-02B — API محل بستری
پایه /Identity/HemoMasterData، همان JWT و grant صریح. Kind: Ward/Room/Bed (ثابت). همه POST. 
- CareLocationList: kind,search?,parentGuid?,active?,pageNumber,pageSize؛ داده guid,name,parentGuid,parentName,active,selectable,version. ParentGuid بخش در اتاق و اتاق در تخت؛ برای بخش ممنوع.
- CareLocationCreate: kind,name,parentGuid? (برای اتاق/تخت الزامی)، پاسخ GUID. فقط والد فعال در مرکز؛ نام/شماره یکتا در محدوده؛ Active=true.
- CareLocationEdit: kind,guid,name,active,version؛ پاسخ 204. والد/مرکز immutable؛ فعال‌سازی نیاز به والد فعال دارد؛ بدون حذف.
- CareBedLookup: search?,wardGuid?,roomGuid?,pageNumber,pageSize؛ فقط تخت با هر سه سطح فعال در مرکز جاری، داده bedGuid,bedNumber,roomGuid,roomName,wardGuid,ward. جستجو بر اساس هر سه نام/شماره.
- Capabilities: careLocationList/Create/Edit و careBedLookup افزوده شد؛ AdmissionCapabilities.careBedLookup اختیاری. پذیرش create/update bedGuid اختیاری؛ نام بخش و شماره تخت از مرجع resolve و snapshot می‌شوند، roomName فقط خروجی است. اگر شناسه موجود تغییر نکند snapshot قدیمی محفوظ؛ در PUT قدیمی تغییر متن پیوند و RoomName را پاک می‌کند. هنوز history اختصاصی و provision/UI/seed باقی است؛ بدون قاعده اشغال یا backfill. تست و نتیجه CI تا این لحظه pending.
