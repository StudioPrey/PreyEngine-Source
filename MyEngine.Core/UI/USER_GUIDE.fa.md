# راهنمای UI در MyEngine

این راهنما مربوط به کامپوننت‌های `UiCanvas`، `UiRect`، `UiImage` و `UiButton` و ابزارهای UI ادیتور است. نام گزینه‌های منو همان نام انگلیسی داخل برنامه نوشته شده است.

## ۱. شروع سریع: ساخت یک دکمه

1. در حالت Edit، از `Outline > + Add > UI > Button` یک دکمه بسازید.
2. اگر Canvas مناسبی وجود نداشته باشد، ادیتور یک `UI Canvas` و دکمهٔ فرزند آن را می‌سازد. این دو با یک Undo حذف می‌شوند.
3. دکمه را در Outline انتخاب کنید. در Inspector بخش‌های `UI Rect`، `UI Image` و `UI Button` دیده می‌شوند.
4. در `UI Image > Color` رنگ دکمه را تنظیم کنید.
5. در `UI Rect`، Anchor و Offset را تنظیم کنید یا در Viewport با ابزار Move آن را بکشید.
6. Play را بزنید. حرکت نشانگر روی دکمه و نگه‌داشتن کلیک، Tintهای Hover و Pressed را نشان می‌دهد.
7. برای اجرای عمل هنگام کلیک، اسکریپت بخش ۹ را به همان دکمه اضافه کنید.
8. برای نگه‌داشتن تغییرات، در حالت Edit صحنه را ذخیره کنید. تغییرات حالت Play با Stop کنار گذاشته می‌شوند.

## ۲. مسیرهای ساخت و انتخاب والد

| مسیر | رفتار |
| --- | --- |
| `Outline > + Add > UI` | ساخت بدون والد صریح؛ برای کنترل‌ها اولین Canvas فعال پیدا‌شده استفاده می‌شود یا Canvas ساخته می‌شود. |
| راست‌کلیک روی یک آبجکت در Outline، سپس `UI` | ساخت زیر آبجکت راست‌کلیک‌شده؛ اگر در زنجیرهٔ والد Canvas نباشد، یک Canvas زیر آن ایجاد می‌شود. |
| `GameObject > UI` | آبجکت انتخاب‌شده به‌عنوان والد استفاده می‌شود؛ در نبود انتخاب، رفتار مشابه ساخت بدون والد است. |
| `Inspector > Add Component > UI` | افزودن کامپوننت به خود آبجکت فعلی؛ این مسیر Canvas والد ایجاد نمی‌کند. |

گزینه‌های ساخت:

- **Canvas:** یک آبجکت با `UiCanvas` و یک `UiRect` کشیده در کل محدوده. `Raycast Target` آن خاموش است تا خودش کل ورودی بازی را نگیرد.
- **Panel:** یک مستطیل رنگی با اندازهٔ اولیهٔ ۴۰۰×۲۴۰ در مرکز والد.
- **Image:** یک مستطیل رنگی با اندازهٔ اولیهٔ ۲۰۰×۶۴ در مرکز والد. در این نسخه Image فقط رنگ تخت دارد.
- **Button:** یک مستطیل ۲۰۰×۶۴ با Image و رفتار دکمه.

این اندازه‌ها برحسب واحد چیدمان Canvas هستند؛ اندازهٔ نمایش پیکسلی به Scale بستگی دارد. Panel و Image به‌صورت پیش‌فرض Raycast دارند؛ برای تصویر تزئینی آن را خاموش کنید.

افزودن Image به آبجکت، در صورت نیاز Rect را هم اضافه می‌کند. افزودن Button، Rect و Image مفقود را نیز اضافه می‌کند. افزودن وابستگی‌ها یک مرحلهٔ Undo است. یک نوع کامپوننت UI از این منو دوباره اضافه نمی‌شود.

## ۳. Canvas: رزولوشن، مقیاس و ترتیب

| فیلد | توضیح |
| --- | --- |
| `Enabled` | فعال‌بودن Canvas. Canvas غیرفعال و UI وابسته به آن نمایش داده نمی‌شوند. |
| `Sort Order` | Canvas با عدد بالاتر روی Canvasهای پایین‌تر رسم و زودتر Hit Test می‌شود. |
| `Reference Size` | رزولوشن مرجع چیدمان؛ پیش‌فرض ۱۹۲۰×۱۰۸۰. این گزینه اندازهٔ پنجرهٔ بازی را عوض نمی‌کند. |
| `Scale Mode: Constant Pixel` | در خروجی بازی، هر واحد UI یک پیکسل است. |
| `Scale Mode: Scale With Screen` | مقیاس از نسبت اندازهٔ خروجی به رزولوشن مرجع محاسبه می‌شود. |
| `Match Width/Height` | صفر: مقیاس براساس عرض؛ یک: براساس ارتفاع؛ بین آن‌ها: ترکیب لگاریتمی دو مقیاس. |
| `Use Safe Area` | در صورت ارسال Safe Area از Host، چیدمان Canvas از آن محدوده استفاده می‌کند. |

فرمول Scale With Screen:

```text
widthScale  = outputWidth  / referenceWidth
heightScale = outputHeight / referenceHeight
scale = exp(log(widthScale) * (1 - match) + log(heightScale) * match)
canvasWidth  = outputWidth  / scale
canvasHeight = outputHeight / scale
```

مثال: خروجی ۹۶۰×۵۴۰ با مرجع ۱۹۲۰×۱۰۸۰، Scale برابر ۰٫۵ دارد. کنترل ۲۰۰×۶۴ به‌اندازهٔ ۱۰۰×۳۲ پیکسل رسم می‌شود. در نسبت تصویر متفاوت، ابعاد Canvas ممکن است دقیقاً برابر Reference Size نباشد.

در Host فعلی Editor و Runtime، Safe Area اختصاصی ارسال نمی‌شود؛ محدودهٔ پیش‌فرض همان کل خروجی است. روشن‌کردن این گزینه به‌تنهایی بریدگی نمایشگر را تشخیص نمی‌دهد.

Canvasهای هم‌مرتبه با شناسهٔ آبجکت مرتب می‌شوند. برای لایه‌هایی مانند HUD و منوی Pause که ترتیب‌شان مهم است، Sort Order متفاوت بگذارید؛ نمونه‌سازی Prefab شناسهٔ جدید می‌سازد.

## ۴. Rect: مختصات، Anchor، Offset و Pivot

مختصات UI از گوشهٔ بالا-چپ شروع می‌شوند؛ X به راست و Y به پایین افزایش پیدا می‌کند. مرجع هر Rect، نزدیک‌ترین Rect والد در همان Canvas است. آبجکت‌های گروه‌بندی بدون Rect این مرجع را تغییر نمی‌دهند.

| فیلد | کاربرد |
| --- | --- |
| `Anchor Min` | نقطهٔ نسبی لبه‌های چپ و بالا در والد. |
| `Anchor Max` | نقطهٔ نسبی لبه‌های راست و پایین در والد. |
| `Offset Min` | فاصلهٔ چپ و بالا از Anchor Min در واحد Canvas. |
| `Offset Max` | فاصلهٔ راست و پایین از Anchor Max در واحد Canvas. |
| `Pivot` | مرجع تألیف؛ تغییر آن به‌تنهایی لبه‌های فعلی را جابه‌جا نمی‌کند. |
| `Clip Children` | بخش بیرون‌زدهٔ فرزندان از Rect را از نمایش و Hit Test حذف می‌کند. |
| `Raycast Target` | اجازهٔ شرکت خود این Rect در Hit Test بازی. |
| `Blocks Pointer` | اجازهٔ گرفتن ورودی Pointer توسط خود این Rect. |

فرمول چیدمان:

```text
left   = parentX + parentWidth  * anchorMinX + offsetMinX
top    = parentY + parentHeight * anchorMinY + offsetMinY
right  = parentX + parentWidth  * anchorMaxX + offsetMaxX
bottom = parentY + parentHeight * anchorMaxY + offsetMaxY
width  = right - left
height = bottom - top
```

سه تنظیم رایج:

| هدف | Anchor Min | Anchor Max | Offset Min | Offset Max |
| --- | --- | --- | --- | --- |
| دکمهٔ ۲۰۰×۶۴ در مرکز | `(0.5, 0.5)` | `(0.5, 0.5)` | `(-100, -32)` | `(100, 32)` |
| دکمهٔ ۲۰۰×۶۴ با فاصلهٔ ۲۰ از بالا و چپ | `(0, 0)` | `(0, 0)` | `(20, 20)` | `(220, 84)` |
| پنل کشیده با حاشیهٔ ۲۰ | `(0, 0)` | `(1, 1)` | `(20, 20)` | `(-20, -20)` |

برای جابه‌جایی بدون تغییر اندازه، مقدار یکسانی به Offset Min و Offset Max اضافه کنید. برای تغییر اندازه از لبهٔ راست/پایین، فقط Offset Max را تغییر دهید.

`Anchor Preset` مقادیر Anchor، Pivot و Offset را بازنویسی می‌کند: نه حالت نقطه‌ای یک کنترل ۲۰۰×۶۴ می‌سازند؛ `Stretch All` کل والد را با Offset صفر پر می‌کند. اندازهٔ سفارشی قبلی با انتخاب Preset حفظ نمی‌شود، ولی Undo دارد.

عرض یا ارتفاع صفر/منفی قابل نمایش و کلیک نیست. چرخش و Scale در World Transform، هندسهٔ UI را تغییر نمی‌دهند؛ برای UI از Rect استفاده کنید.

## ۵. ویرایش در Viewport و تفاوت با Play

- کلیک چپ روی کنترل، آن را انتخاب می‌کند. انتخاب در Edit رویداد `Clicked` اجرا نمی‌کند.
- برای انتخاب Canvas از Outline استفاده کنید. Rectهای معمولی حتی با Raycast خاموش در Edit قابل انتخاب‌اند.
- **Move:** کنترل را با کلیک چپ بکشید؛ هر Drag کامل یک Undo است.
- **Scale:** دستگیرهٔ پایین-راست کنترل انتخاب‌شده را بکشید. حداقل اندازهٔ این ابزار یک واحد Canvas است.
- **Rotate:** UI فعلی مستطیل محورهم‌راستا است و چرخش UI پشتیبانی نمی‌شود.
- Escape یا از‌دست‌رفتن فوکوس، Drag ناتمام UI را لغو می‌کند.
- تغییر اندازهٔ Viewport هنگام Drag نیز عملیات را لغو می‌کند تا تبدیل مختصات وسط عملیات عوض نشود.

در نمایش صحنهٔ اصلاح‌شده، UI داخل یک قاب با اندازهٔ خروجی تنظیم‌شدهٔ پروژه، حول مبدأ صحنه پیش‌نمایش می‌شود. راست‌Drag و Wheel دوربین ویرایش، قاب UI را همراه صحنه جابه‌جا و بزرگ/کوچک می‌کنند؛ Anchor، Offset و Transform ذخیره‌شده تغییر نمی‌کنند. کادر انتخاب و مکان کلیک از همان تبدیل نمایش استفاده می‌کنند.

در Play، UI دوباره روی کل تصویر بازی رسم می‌شود و از Pan/Zoom دوربین ویرایش مستقل است. اندازهٔ واقعی Play همان اندازهٔ Render Target پنل بازی است؛ اختلاف نسبت تصویر آن با خروجی پروژه می‌تواند چیدمان Responsive را تغییر دهد. برای مقایسهٔ دقیق اندازه‌ها، نسبت تصویر یکسان در نظر بگیرید.

## ۶. رنگ، Button و عبور ورودی

`UiImage.Color` رنگ RGBA است. آلفای صفر، تصویر را پنهان می‌کند، ولی Raycast را خاموش نمی‌کند.

`UiButton` این گزینه‌ها را دارد:

- `Interactable`: امکان کلیک دکمه؛ خاموش‌بودن آن لزوماً ورودی را به عناصر پشت دکمه عبور نمی‌دهد.
- `Hover Tint`: رنگ ضرب‌شونده هنگام قرارگرفتن Pointer روی Rect.
- `Pressed Tint`: رنگ ضرب‌شونده هنگام Capture دکمه.
- `Disabled Tint`: رنگ ضرب‌شونده هنگام `Interactable = false`.

Tint با رنگ Image ضرب می‌شود. Tint سفید رنگ اصلی را حفظ می‌کند و Tint خاکستری آن را تیره‌تر می‌کند. خاموش‌کردن خود کامپوننت Button با غیرفعال‌کردن Interactable متفاوت است: Rect/Image می‌توانند همچنان فعال باشند، ولی رفتار Button اجرا نمی‌شود.

برای تصویر تزئینی یا ظرف چیدمان که نباید ورودی بازی را بگیرد، `Raycast Target` را خاموش کنید. این کار Raycast فرزندان را غیرفعال نمی‌کند. برای مسدودکردن کلیک پشت یک پنل، Raycast Target و Blocks Pointer را روشن نگه دارید.

کلیک معتبر با Press روی کنترل و Release روی همان کنترل کامل می‌شود. خروج Pointer هنگام نگه‌داشتن کلیک، Capture را فوراً از بین نمی‌برد؛ Release بیرون کنترل کلیک تولید نمی‌کند. UI کل ژست گرفته‌شده، ازجمله Release بیرون، را از APIهای اصلی Pointer/کلیک چپ بازی مصرف می‌کند. ژستی که از بازی شروع شده، وسط مسیر به کلیک UI تبدیل نمی‌شود.

این مصرف ورودی شامل کیبورد، کلیک راست/وسط و API خام چندلمسی نیست. اگر اسکریپت مستقیماً ورودی خام دستگاه را می‌خواند، باید سیاست ورودی خودش را اعمال کند.

## ۷. سلسله‌مراتب، لایه‌ها و Clipping

یک ساختار نمونه:

```text
UI Canvas
  Menu Panel
    Start Button
    Settings Button
  Decorative Image
```

چیدمان دکمه‌ها نسبت به Rect پنل محاسبه می‌شود. ابتدا والد و سپس فرزندان به‌ترتیب سلسله‌مراتب رسم می‌شوند. فرزند دیرتر، روی فرزند قبلی قرار می‌گیرد. گزینه‌های `Send Backward` و `Bring Forward` در UI Rect ترتیب خواهر/برادرها را تغییر می‌دهند.

Clip Children فقط فرزندان را به Rect والد محدود می‌کند؛ خود والد از Clip ارث‌رسیده استفاده می‌کند. مرز Canvas همیشه Clip دارد. بخش بریده‌شده در Edit و Play قابل کلیک نیست.

Canvas تو‌در‌تو مرز مختصات و Clip مستقلی شروع می‌کند؛ برای محدودکردن معمولی فرزندان از Panel/Rect استفاده کنید. فعال‌بودن اجداد همچنان روی Canvas تو‌در‌تو اثر دارد. خاموش‌کردن آبجکت یا Rect والد، زیرشاخهٔ UI را غیرفعال می‌کند.

## ۸. Undo، ذخیره، Prefab و Play

- ساخت، افزودن/حذف کامپوننت، تغییر ویژگی‌ها، حرکت و Resize در تاریخچهٔ Undo ثبت می‌شوند.
- از دکمه‌های Undo/Redo ادیتور یا `Ctrl+Z` و `Ctrl+Y` استفاده کنید. میان‌برهای عمومی هنگام تایپ در فیلد متن نادیده گرفته می‌شوند.
- برای حذف کامپوننت UI روی عنوان همان بخش در Inspector راست‌کلیک کنید.
- Scene و Prefab، ویژگی‌های تألیفی UI و ترتیب فرزندان را ذخیره می‌کنند.
- مختصات محاسبه‌شده، Hover، Capture و delegateهای رویداد ذخیره نمی‌شوند.
- Play از Clone صحنه استفاده می‌کند. رویدادها را در lifecycle اسکریپت دوباره متصل کنید.
- Undo فعلی با ورود/خروج Play و تغییر Scene پاک می‌شود؛ برای حفظ کارتان صحنه را پیش از Play ذخیره کنید.
- داده‌های قدیمی `Canvas`، `RectTransform`، `UIImage`، `UIText` و `UIButton` به UI جدید تبدیل خودکار نمی‌شوند. نام‌های جدید به بزرگی/کوچکی حروف حساس‌اند.

## ۹. نمونهٔ اسکریپت کلیک

فایل `ButtonColorDemo.cs` را در پوشهٔ `Assets` پروژهٔ بازی بسازید. پس از کامپایل، از `Inspector > Add Component > Scripts` آن را به آبجکت Button اضافه کنید. این اسکریپت با هر کلیک رنگ Image را عوض می‌کند:

```csharp
using MyEngine.Core.Scripting;
using MyEngine.Core.UI;

public sealed class ButtonColorDemo : Script
{
    private UiButton? _button;
    private UiImage? _image;
    private bool _alternate;

    protected override void Start()
    {
        _button = GetComponent<UiButton>();
        _image = GetComponent<UiImage>();
        if (_button != null) _button.Clicked += HandleClick;
    }

    private void HandleClick()
    {
        if (!Enabled || !gameObject.ActiveInHierarchy || _image == null) return;
        _alternate = !_alternate;
        _image.Color = _alternate ? new UiColor(70, 200, 120) : new UiColor(80, 145, 230);
    }

    public override void OnDetach()
    {
        if (_button != null) _button.Clicked -= HandleClick;
        _button = null;
        _image = null;
        base.OnDetach();
    }
}
```

نام کلاس و فایل را یکسان بگذارید. اگر Button را هنگام اجرا حذف و با نمونهٔ دیگری جایگزین کنید، اتصال رویداد اسکریپت هم باید به نمونهٔ جدید منتقل شود؛ مثال بالا برای کامپوننت‌هایی است که در طول اجرا جایگزین نمی‌شوند.

نمونهٔ تنظیم Rect از کد:

```csharp
var rect = GetComponent<UiRect>();
if (rect != null)
{
    rect.Layout = new UiLayoutSpec(
        new UiVec2(0.5f, 0.5f),
        new UiVec2(0.5f, 0.5f),
        new UiVec2(0.5f, 0.5f),
        new UiVec2(-100, -32),
        new UiVec2(100, 32));
}
```

## ۱۰. عیب‌یابی

| نشانه | موارد بررسی |
| --- | --- |
| کنترل دیده نمی‌شود | Canvas در زنجیرهٔ والد، Enabled آبجکت/اجداد/کامپوننت‌ها، وجود Rect و Image، آلفا، مثبت‌بودن ابعاد و Clipping. |
| تصویر هست ولی کلیک اجرا نمی‌شود | Play فعال باشد؛ Button و Interactable روشن باشند؛ Rect دارای Raycast Target و Blocks Pointer باشد؛ اسکریپت کامپایل و متصل شده باشد. |
| کلیک به کنترل پشت نمی‌رسد | Rect جلویی—even با تصویر شفاف یا Button غیرقابل تعامل—می‌تواند ورودی را بگیرد؛ Raycast تصویر تزئینی را خاموش کنید. |
| Transform را تغییر می‌دهم ولی UI حرکت نمی‌کند | موقعیت UI با Anchor/Offset تعیین می‌شود. |
| اندازه پس از Preset تغییر کرده | Preset، Offsetها و اندازه را بازنویسی می‌کند؛ Undo کنید یا اندازهٔ دلخواه را دوباره تنظیم کنید. |
| نسبت Edit و Play متفاوت است | رزولوشن خروجی پروژه، نسبت Viewport، Reference Size، Scale Mode و Match را مقایسه کنید. |
| رنگ Hover/Pressed دقیقاً رنگ انتخابی نیست | Tint در رنگ پایهٔ Image ضرب می‌شود. |
| Safe Area ظاهراً اثری ندارد | Host فعلی ناحیهٔ امن اختصاصی ارسال نمی‌کند. |
| بعد از Stop تغییرات ناپدید شده | تغییرات Play مربوط به Clone موقت بوده‌اند؛ تغییر ماندگار را در Edit انجام دهید. |

## ۱۱. امکانات فعلی و محدودیت‌ها

قابل استفاده: Canvas صفحه‌ای، Anchor/Offset، Clipping، مستطیل رنگی، Button با Pointer اصلی، چند Canvas، Inspector، انتخاب/حرکت/Resize، Undo/Redo و ذخیرهٔ Scene/Prefab.

هنوز پیاده‌سازی نشده: متن و فونت، اتصال Texture به UiImage، Input Field، Slider، Scroll View، ناوبری کیبورد/گیم‌پد، چند Pointer هم‌زمان و Canvas در فضای World بازی. پیش‌نمایش قاب UI داخل Scene فقط ابزار ویرایش است و نوع Canvas زمان اجرا را تغییر نمی‌دهد.

## ۱۲. اعتبارسنجی توسعه‌دهنده

از پوشهٔ `src`:

```powershell
dotnet run --project tests/UiRegression -c Release
dotnet run --project tests/RuntimeRegression -c Release
dotnet build MyEngine.Editor/MyEngine.Editor.csproj --no-restore
dotnet build MyEngine.Runtime/MyEngine.Runtime.csproj --no-restore
```

تست‌های خودکار جای بررسی تعاملی را کامل نمی‌گیرند. برای بررسی Viewport: کنترل بسازید، Anchor/Offset را یادداشت کنید، با راست‌Drag و Wheel حرکت کنید، کنترل را در مکان جدید انتخاب و جابه‌جا کنید، Undo بزنید و سپس Play/Stop را بررسی کنید. حرکت دوربین به‌تنهایی نباید مقادیر تألیفی UI یا وضعیت Dirty صحنه را تغییر دهد.
