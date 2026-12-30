namespace EmployeeManagement.Helpers;

/// <summary>
/// All UI strings in one place. Change any value here and it updates everywhere.
/// Currently set to Farsi (Persian). Change to English or any language.
/// </summary>
public static class S
{
    // Put an RTL mark immediately before the neutral colon so it stays with its Persian label
    // when the value that follows is numeric, Latin, or an exception message.
    private const string RtlColon = "\u200F:";
    public static string WithColon(string label) => string.Concat(label, RtlColon);
    /// <summary>Formats a label/value pair for the Persian UI, including Persian digit glyphs.</summary>
    public static string LabelValue(string label, object? value)
        => $"{WithColon(label)} {PersianDigits.ToPersian(value?.ToString())}";

    // ═══════════════════════════════════════════════════════════
    //  APP / GENERAL
    // ═══════════════════════════════════════════════════════════
    public const string AppTitle            = "سیستم مدیریت اعضا";
    public const string Login               = "ورود به سیستم";
    public const string SignIn              = "ورود";
    public const string SignOut             = "خروج";
    public const string Username            = "نام کاربری";
    public const string Password            = "رمز عبور";
    public const string EnterCredentials    = "نام کاربری و رمز عبور را وارد کنید";
    public const string InvalidCredentials  = "نام کاربری یا رمز عبور اشتباه است";
    public const string EnterUsernamePass   = "لطفاً نام کاربری و رمز عبور را وارد کنید";
    public const string UsernameTooShort    = "حداقل ۳ کاراکتر باشد";
    public const string UsernameInvalidChars = "فقط حروف، عدد و _ . - مجاز است";
    public const string PasswordTooShort    = "حداقل ۸ کاراکتر باشد";
    public const string PasswordPolicy      = "حداقل ۸ کاراکتر شامل حرف و عدد باشد";
    public const string ConnectionError     = "خطای اتصال";
    public const string ConnectionStringHint = "فقط SQL Server محلی مجاز است؛ رمز عبور را در متغیر محیطی یا سامانه امن نگه دارید";
    public const string AllRightsReserved   = "تمامی حقوق محفوظ است";
    public const string Version             = "نسخه";
    public const string Demo                = "نسخه آزمایشی";
    public const string User                = "کاربر";
    public const string Error               = "خطا";
    public const string Success             = "موفق";
    public const string Confirm             = "تأیید";
    public const string Cancel              = "انصراف";
    public const string Close               = "بستن";
    public const string Save                = "ذخیره";
    public const string Clear               = "پاک کردن";
    public const string Delete              = "حذف";
    public const string Edit                = "ویرایش";
    public const string Add                 = "افزودن";
    public const string Export              = "خروجی";
    public const string Import              = "ورود اطلاعات";
    public const string Search              = "جستجو";
    public const string All                 = "همه";
    public const string Active              = "فعال";
    public const string Inactive            = "غیرفعال";
    public const string Yes                 = "بله";
    public const string No                  = "خیر";
    public const string NoDataFound         = "داده‌ای یافت نشد";
    public const string TemplateSaved       = "قالب ذخیره شد!";
    public const string Exported            = "خروجی ذخیره شد!";
    public const string ImportComplete      = "ورود اطلاعات انجام شد";

    // ═══════════════════════════════════════════════════════════
    //  NAVIGATION
    // ═══════════════════════════════════════════════════════════
    public const string NavDashboard        = "داشبورد";
    public const string NavEmployees        = "کارکنان";
    public const string NavDeletedEmployees = "کارکنان حذف‌شده";
    public const string NavDepartments      = "دپارتمان‌ها";
    public const string NavCreateOrder      = "ایجاد حکم";
    public const string NavOrderHistory     = "تاریخچه احکام";
    public const string NavTimeTracking     = "حضور و غیاب";
    public const string NavImport           = "ورود اطلاعات";
    public const string NavImportCorrections = "اصلاح ردیف‌های ذخیره‌شده";
    public const string NavSettings         = "تنظیمات";
    public const string NavMenu             = "منو";
    public const string NavBackup           = "پشتیبان‌گیری";
    public const string NavExcelMerge        = "ترکیب اکسل";
    public const string Fullscreen           = "تمام‌صفحه";
    public const string ExitFullscreen       = "خروج از تمام‌صفحه";
    public const string FullscreenHint       = "برای خروج کلید Esc را بزنید";

    // ═══════════════════════════════════════════════════════════
    //  DASHBOARD
    // ═══════════════════════════════════════════════════════════
    public const string GoodMorning         = "صبح بخیر";
    public const string GoodAfternoon       = "عصر بخیر";
    public const string GoodEvening         = "شب بخیر";
    public const string KeyMetrics          = "شاخص‌های کلیدی";
    public const string TotalEmployees      = "کل کارکنان";
    public const string ActiveOrders        = "احکام فعال";
    public const string CompletedOrders     = "تکمیل شده";
    public const string RemoteDays          = "روزهای دورکاری";
    public const string InCompanyDays       = "روزهای حضوری";
    public const string Departments         = "دپارتمان‌ها";
    public const string PendingInProgress   = "در انتظار / جاری";
    public const string Fulfilled           = "انجام شده";
    public const string ThisMonth           = "این ماه";
    public const string OrgUnits            = "واحدهای سازمانی";
    public const string Employees           = "کارکنان";
    public const string EmployeeCount       = "نفر";
    public const string NewEmployeesThisMonth = "کارکنان جدید";
    public const string AverageAge          = "میانگین سن";
    public const string Age                 = "سن";
    public const string AverageService      = "میانگین سابقه کار";
    public const string Year                = "سال";
    public const string EmployeeTrend       = "روند تغییرات تعداد کارکنان";
    public const string DepartmentDistribution = "توزیع کارکنان بر اساس واحد";
    public const string AttendanceOverview  = "وضعیت حضور و غیاب";
    public const string AttendanceRate      = "نرخ حضور";
    public const string Last6Months         = "۶ ماه اخیر";
    public const string RemindersAndUpdates = "یادآوری و اطلاعات";
    public const string LongestService      = "بیشترین سنوات خدمت";
    public const string BirthdaysThisMonth  = "کارکنان با روز تولد در این ماه";
    public const string ViewAll             = "مشاهده همه";
    public const string OrderUnit           = "حکم";
    public const string DepartmentUnit      = "واحد";

    // ═══════════════════════════════════════════════════════════
    //  EMPLOYEE
    // ═══════════════════════════════════════════════════════════
    public const string AddEmployee         = "افزودن کارمند";
    public const string EditEmployee        = "ویرایش کارمند";
    public const string AddNewEmployee      = "افزودن کارمند جدید";
    public const string EmpNumberAuto       = "شماره پرسنلی به صورت خودکار";
    public const string EmpNumber           = "شماره پرسنلی";
    public const string FirstName           = "نام";
    public const string LastName            = "نام خانوادگی";
    public const string FullName            = "نام و نام خانوادگی";
    public const string FatherName          = "نام پدر";
    public const string NationalCode        = "کد ملی";
    public const string Passport            = "شماره شناسنامه";
    public const string BirthDate           = "تاریخ تولد";
    public const string Phone               = "تلفن";
    public const string Email               = "ایمیل";
    public const string BankAccount         = "شماره حساب بانکی";
    public const string Address             = "آدرس";
    public const string Department          = "دپارتمان";
    public const string Position            = "سمت";
    public const string CompanyCode         = "کد شرکت";
    public const string HireDate            = "تاریخ استخدام";
    public const string ExitDate            = "تاریخ خروج";
    public const string Salary              = "حقوق";
    public const string Education           = "آموزش";
    public const string AcademicDegree      = "مدرک تحصیلی";
    public const string MilitaryService     = "خدمت سربازی";
    public const string MilitaryStatus      = "وضعیت خدمت";
    public const string MilitaryExemptionType = "نوع معافیت";
    public const string MilitaryServiceEndDate = "تاریخ اتمام خدمت";
    public const string MilitaryCompleted   = "پایان خدمت";
    public const string MilitaryExempt      = "معاف";
    public const string MilitaryServing     = "در حال خدمت";
    public const string MilitaryNotApplicable = "مشمول نیست";
    public const string SearchNameNC        = "جستجو نام، کد ملی، آموزش...";
    public const string Status              = "وضعیت";
    public const string Father              = "پدر";
    public const string NC                  = "کد ملی";
    public const string Code                = "کد";

    // ── Validation ──
    public const string FirstNameRequired   = "نام الزامی است";
    public const string LastNameRequired    = "نام خانوادگی الزامی است";
    public const string NCRequired          = "کد ملی الزامی است";
    public const string NC10Digits          = "کد ملی باید ۱۰ رقم باشد";
    public const string BankAccount24       = "شماره حساب باید ۲۴ کاراکتر باشد";
    public const string InvalidSalary       = "مبلغ حقوق نامعتبر است";
    public const string SelectDepartment    = "لطفاً دپارتمان را انتخاب کنید";
    public const string BirthInPast         = "تاریخ تولد باید در گذشته باشد";
    public const string ExitAfterHire       = "تاریخ خروج باید بعد از استخدام باشد";
    public const string EnterDate           = "تاریخ معتبر وارد کنید";
    public const string ConfirmDelete       = "کارمند به بخش حذف‌شده‌ها منتقل می‌شود و تا پاک‌سازی دائمی قابل بازگردانی است. ادامه می‌دهید؟";
    public const string DeletedEmployees    = "کارکنان حذف‌شده";
    public const string Restore             = "بازگردانی";
    public const string RestoreEmployee     = "بازگردانی کارمند";
    public const string PermanentlyDelete   = "حذف دائمی";
    public const string ClearDeletedEmployees = "پاک‌سازی حذف‌شده‌ها";
    public const string DeletedAt           = "تاریخ حذف";
    public const string ConfirmPermanentDelete = "این کارمند و سوابق وابستهٔ او برای همیشه پاک می‌شود. ادامه می‌دهید؟";
    public const string ConfirmClearDeleted = "همهٔ کارکنان حذف‌شده و سوابق وابستهٔ آن‌ها برای همیشه پاک می‌شوند. ادامه می‌دهید؟";
    public const string NoDeletedEmployees  = "کارمند حذف‌شده‌ای وجود ندارد";
    public const string DeletedEmployeesHint = "این فهرست تا زمان پاک‌سازی دائمی، اطلاعات کارمند و سوابق وابسته را نگه می‌دارد.";

    // ═══════════════════════════════════════════════════════════
    //  EMPLOYEE CARD (only these 5 shown)
    // ═══════════════════════════════════════════════════════════
    public const string CardFather          = "پدر\u200F:";
    public const string CardNC              = "کد ملی\u200F:";
    public const string CardCode            = "کد\u200F:";

    // ═══════════════════════════════════════════════════════════
    //  SECTIONS
    // ═══════════════════════════════════════════════════════════
    public const string SectionIdentity     = "اطلاعات هویتی";
    public const string SectionContact      = "اطلاعات تماس";
    public const string SectionEmployment   = "اطلاعات شغلی";
    public const string SectionEducation    = "آموزش و تحصیلات";
    public const string SectionMilitary     = "وضعیت خدمت سربازی";
    public const string SectionAssignment   = "تخصیص";
    public const string SectionOrderDetails = "جزئیات حکم";

    // ═══════════════════════════════════════════════════════════
    //  DEPARTMENT
    // ═══════════════════════════════════════════════════════════
    public const string AddEditDept         = "افزودن / ویرایش دپارتمان";
    public const string DeptName            = "نام دپارتمان";
    public const string DeptColor           = "رنگ";
    public const string DeptHead            = "رئیس / مدیرکل";
    public const string DeptDeputy          = "معاون";
    public const string DeptManager         = "مدیر / سرپرست";
    public const string ExistingDepts       = "دپارتمان‌های موجود";
    public const string DeptsNote          = "ساختار سازمانی، رنگ و سرپرست هر دپارتمان.";
    public const string DeptAdded           = "دپارتمان اضافه شد";
    public const string DeptUpdated         = "دپارتمان به‌روزرسانی شد";
    public const string EnterDeptName       = "نام دپارتمان را وارد کنید";
    public const string InvalidLength       = "مقدار وارد شده بیش از حد مجاز است";
    public const string ValidationUnavailable = "اعتبارسنجی این فیلد انجام نشد؛ مقدار را دوباره بررسی کنید";
    public const string CannotDelete        = "امکان حذف نیست";
    public const string HasEmployees        = "کارمند دارد";
    public const string DeleteDept          = "حذف دپارتمان";

    // ═══════════════════════════════════════════════════════════
    //  ORDER
    // ═══════════════════════════════════════════════════════════
    public const string NewOrder            = "حکم جدید";
    public const string CreateOrder         = "ایجاد حکم";
    public const string CreateAndExport     = "ایجاد و خروجی";
    public const string OrderNumber         = "شماره حکم";
    public const string OrderTitle          = "عنوان";
    public const string OrderType           = "نوع حکم";
    public const string OrderDescription    = "شرح";
    public const string OrderPriority       = "اولویت";
    public const string OrderStatus         = "وضعیت حکم";
    public const string OrderCreatedAt      = "تاریخ ایجاد حکم";
    public const string DueDate             = "مهلت";
    public const string SelectEmployee      = "کارمند را انتخاب کنید";
    public const string EnterTitle          = "عنوان را وارد کنید";
    public const string OrderCreated        = "حکم ایجاد شد";
    public const string PriorityLow         = "کم";
    public const string PriorityNormal      = "عادی";
    public const string PriorityHigh        = "زیاد";
    public const string PriorityUrgent      = "فوری";

    // ── Order History ──
    public const string OrderHistory        = "تاریخچه احکام";
    public const string Today               = "امروز";
    public const string ThisWeek            = "این هفته";
    public const string ThisYear            = "امسال";
    public const string Custom              = "سفارشی";
    public const string From                = "از";
    public const string To                  = "تا";
    public const string Apply               = "اعمال";
    public const string Pending             = "در انتظار";
    public const string InProgress          = "در حال انجام";
    public const string Completed           = "تکمیل شده";
    public const string Cancelled           = "لغو شده";
    public const string MarkCompleted       = "تکمیل شده";
    public const string MarkInProgress      = "در حال انجام";
    public const string CancelOrder         = "لغو حکم";
    public const string DeleteOrder         = "حذف حکم";
    public const string GeneratePDF         = "ایجاد PDF";
    public const string DeleteThisOrder     = "این حکم حذف شود؟";
    public const string EmpNotFound         = "کارمند یافت نشد";
    public const string OrderPDFSaved       = "فایل PDF حکم ذخیره شد";

    // ═══════════════════════════════════════════════════════════
    //  TIME TRACKING
    // ═══════════════════════════════════════════════════════════
    public const string TimeTracking        = "حضور و غیاب";
    public const string AttendanceRecords   = "سوابق حضور و غیاب";
    public const string ManualAttendance    = "ثبت دستی";
    public const string ManualAttendanceTitle = "ثبت دستی حضور و غیاب";
    public const string ManualAttendanceHint = "کارمند، نوع حضور، تاریخ و تعداد روز را وارد کنید";
    public const string AttendanceSaved     = "رکورد حضور و غیاب ثبت شد";
    public const string CurrentMonthAttendance = "جمع حضور ماه جاری";
    public const string ImportExcel         = "ورود از اکسل";
    public const string UseTemplate         = "استفاده از قالب";
    public const string Period              = "دوره";
    public const string AllTime             = "کل زمان";
    public const string NoRecords           = "رکوردی یافت نشد";
    public const string ImportedRecords     = "رکورد وارد شد";
    public const string Remote              = "دورکاری";
    public const string InCompany           = "حضوری";
    public const string AttendanceRemoteMark = "د";
    public const string AttendanceInCompanyMark = "ح";
    public const string TotalDays           = "مجموع روزها";
    public const string AttendanceType      = "نوع حضور";
    public const string AttendanceCategory  = "دسته حضور";
    public const string AttendanceDate      = "تاریخ";
    public const string RecordDate          = "تاریخ ثبت حضور";
    public const string AttendanceNotes     = "توضیحات";
    public const string EmployeeName        = "نام کارمند";
    public const string EmployeeDepartment  = "دپارتمان کارمند";
    public const string AttendanceDetails   = "ریز سوابق";
    public const string EmployeeDaySummary  = "خلاصه روزهای هر کارمند";
    public const string ReportScope         = "محدوده گزارش";
    public const string ReportPeriod        = "بازه گزارش";
    public const string FilterMethod        = "روش انتخاب بازه";
    public const string DateRange           = "بازه تاریخی (از / تا)";
    public const string LastNDays           = "آخرین تعداد روز";
    public const string CurrentShamsiMonth  = "ماه جاری";
    public const string CurrentShamsiYear   = "سال جاری";
    public const string FirstFifteenDays    = "۱۵ روز اول ماه جاری";
    public const string LastTwoMonths       = "دو ماه اخیر";
    public const string AttendanceDaysFilter = "فیلتر مجموع روزهای حضور";
    public const string NoAttendanceDaysFilter = "بدون فیلتر تعداد روز";
    public const string AtLeastAttendanceDays = "حداقل تعداد روز";
    public const string ExactlyAttendanceDays = "دقیقاً این تعداد روز";
    public const string AtMostAttendanceDays = "حداکثر تعداد روز";
    public const string NumberOfDays        = "تعداد روز";
    public const string Day                 = "روز";
    public const string SelectedEmployees   = "کارکنان انتخاب‌شده";
    public const string SelectEmployees     = "انتخاب کارکنان";
    public const string EmployeeSelection   = "انتخاب کارکنان برای گزارش";
    public const string ExportFormat        = "فرمت خروجی";
    public const string ExportToWord        = "خروجی ورد";
    public const string ReportCreatedAt     = "تاریخ تهیه گزارش";
    public const string RecordCount         = "تعداد رکورد";
    public const string InvalidDateRange    = "تاریخ «از» باید پیش از یا برابر تاریخ «تا» باشد";
    public const string EnterValidDayCount  = "تعداد روز معتبر وارد کنید";
    public const string EnterValidAttendanceDays = "تعداد روز حضور را به‌صورت عددی بزرگ‌تر از صفر وارد کنید";
    public const string SelectEmployeesFirst= "حداقل یک کارمند را انتخاب کنید";
    public const string NoEmployeesAvailable= "کارمندی برای انتخاب وجود ندارد";
    public const string AttendanceDetailView = "خلاصه کارکنان";
    public const string AttendanceMonthlyView = "نمای ماهانه";
    public const string AttendanceView       = "نمایش حضور و غیاب";
    public const string AttendanceEmployeeSummary = "خلاصه حضور کارکنان";
    public const string AttendanceMonth      = "ماه حضور و غیاب";
    public const string SelectedMonthAttendance = "جمع حضور ماه انتخاب‌شده";
    public const string SearchNationalCode   = "جست‌وجوی کد ملی";
    public const string ViewEmployeeAttendanceHistory = "مشاهده سوابق حضور و غیاب";
    public const string EmployeeAttendanceHistory = "سوابق حضور و غیاب کارمند";
    public const string AttendanceYear       = "سال حضور و غیاب";
    public const string AllMonths            = "همه ماه‌ها";
    public const string DayName              = "نام روز";
    public const string ExportAnnualAttendanceTemplate = "خروجی سالانه با قالب";
    public const string ExportMonthlyAttendanceTemplate = "خروجی ماهانه با قالب";
    public const string ExportMonthlyAttendance = "خروجی ماهانه";
    public const string MonthlyAttendanceExcelExport = "خروجی اکسل ماهانه حضور و غیاب";
    public const string MonthlyAttendanceExcelImport = "ورود اکسل ماهانه حضور و غیاب";
    public const string MonthlyAttendanceDefaultSheet = "حضور و غیاب";
    public const string MonthlyAttendanceStandardTemplate = "قالب استاندارد";
    public const string MonthlyAttendanceLayoutHint = "فایل قالب شخصی اختیاری است؛ اگر انتخاب نشود، فایل استاندارد با نام، نام خانوادگی، کد ملی و روزهای ۱ تا ۳۱ ساخته می‌شود. فقط همین ستون‌ها در قالب تغییر می‌کنند.";
    public static string MonthlyAttendanceImportHint
        => $"ماه مربوط به ستون‌های روز را انتخاب کنید. {AttendanceInCompanyMark} = حضوری، {AttendanceRemoteMark} = دورکاری و خانه خالی = بدون ثبت.";
    public const string MonthlyAttendanceDataEndRow = "آخرین ردیف کارکنان (اختیاری)";
    public const string MonthlyAttendanceMarksImported = "علامت حضور و غیاب وارد شد";
    public const string MonthlyAttendanceImportErrors = "خطا در فایل";
    public const string MonthlyAttendanceNationalCodeRequired = "ستون «کد ملی» در سرستون‌ها پیدا نشد";
    public const string MonthlyAttendanceDayHeadersRequired = "هیچ سرستون روزی از ۱ تا ۳۱ پیدا نشد";
    public const string MonthlyAttendanceIdentityHeadersRequired = "حداقل ستون نام و نام خانوادگی، نام کامل یا کد ملی لازم است";
    public const string MonthlyAttendanceNationalCodeMissing = "کد ملی این ردیف خالی است";
    public const string MonthlyAttendanceEmployeeNotFound = "کد ملی این کارمند در پایگاه داده پیدا نشد";
    public const string MonthlyAttendanceInvalidMonthDay = "این روز در ماه انتخاب‌شده وجود ندارد";
    public static string MonthlyAttendanceInvalidMark
        => $"فقط «{AttendanceInCompanyMark}» برای حضوری یا «{AttendanceRemoteMark}» برای دورکاری مجاز است";
    public const string MonthlyAttendanceTemplateRequired = "یک فایل قالب اکسل با پسوند .xlsx انتخاب کنید";
    public const string MonthlyAttendanceInvalidRows = "ردیف شروع داده باید بعد از ردیف سرستون باشد";
    public const string MonthlyAttendanceInvalidEndRow = "آخرین ردیف کارکنان باید برابر یا بعد از ردیف شروع داده باشد";
    public const string MonthlyAttendanceTemplateCapacity = "ناحیه تعیین‌شده برای همه کارکنان جا ندارد";
    public const string MonthlyAttendanceExported = "خروجی ماهانه حضور و غیاب آماده شد";

    // ═══════════════════════════════════════════════════════════
    //  TEMPLATES & EXPORT
    // ═══════════════════════════════════════════════════════════
    public const string Templates           = "قالب‌ها";
    /// <summary>Tooltip/label for the button that swaps the employee table for the card grid.</summary>
    public const string ToggleView          = "نمای کارتی";
    public const string OrderTemplates      = "قالب‌های احکام";
    public const string DownloadWordTpl     = "دانلود قالب ورد";
    public const string DownloadExcelEmpTpl = "دانلود قالب اکسل کارکنان";
    public const string DownloadExcelTimeTpl= "دانلود قالب اکسل حضور و غیاب";
    public const string SelectTemplate      = "انتخاب قالب";
    public const string ExportPDF           = "خروجی PDF";
    public const string ExportWord          = "خروجی با قالب ورد";
    public const string ExportExcel         = "خروجی اکسل";
    public const string TimeReport          = "گزارش حضور و غیاب";
    public const string NoTemplates         = "قالبی یافت نشد";
    public const string CreateOrderFor      = "ایجاد حکم برای";
    public const string OpenFolder          = "باز کردن پوشه";
    public const string SelectWordTemplate  = "انتخاب قالب ورد";
    public const string TemplateFolder      = "پوشه قالب‌ها";
    public const string ConfigureTemplate   = "تنظیم قالب خروجی";
    public const string ExportWithTemplate  = "خروجی با قالب";
    public const string TemplateFile        = "فایل قالب";
    public const string TemplateSheet       = "شیت قالب";
    public const string DataStartRow        = "ردیف شروع داده";
    public const string DataStartColumn     = "ستون شروع داده";
    public const string TemplateFieldRow    = "ردیف سرستون / جای‌نگهدار";
    public const string DataEndRow          = "آخرین ردیف ناحیه داده";
    public const string DataEndRowHint      = "ردیف سرستون/جای‌نگهدار فقط برای تشخیص فیلد است و تغییر نمی‌کند؛ خالی = تشخیص خودکار. برای حفظ شماره‌گذاری یا مقادیر ثابت هر ردیف، آخرین ردیف ناحیه داده را تعیین کنید؛ پاورقی از ردیف بعد شروع می‌شود.";
    public const string MinimumRowsPerSheet = "حداقل ردیف هر شیت";
    public const string MaximumRowsPerSheet = "حداکثر ردیف هر شیت";
    public const string TemplateFields      = "فیلدهای قابل استفاده";
    public const string TemplateFieldSearch = "جست‌وجوی نام فیلد";
    public const string SelectTemplateField = "فیلد انتخابی";
    public const string SelectedTemplateToken = "نام فیلد انتخاب‌شده";
    public const string CopyTemplateField   = "کپی نام فیلد";
    public const string OpenTemplateEditor  = "باز کردن و ویرایش فایل";
    public const string LoadTemplateSheets  = "خواندن فهرست شیت‌ها";
    public const string TemplateWorkflowHint = "فایل را در Excel یا Word باز کنید، نام فارسی فیلد را از این صفحه کپی و مستقیماً در خود فایل جای‌گذاری کنید.";
    public const string TemplateLayoutHint  = "در Excel ظاهر فایل را ویرایش کنید؛ برای نگه‌داشتن سرستون‌ها، ردیف سرستون/جای‌نگهدار را پیش از ردیف شروع داده تعیین کنید.";
    public const string WordTemplateLayoutHint = "فایل را در Word باز کنید و نام فارسی فیلد را در یک پاراگراف یا خانهٔ جدول قرار دهید؛ سپس فایل را ذخیره کنید.";
    public const string TemplateSheetHint   = "برای خواندن نام شیت‌ها فقط این دکمه را بزنید؛ محتوای کامل فایل در این صفحه بارگذاری نمی‌شود.";
    public const string TemplateOpenedInEditor = "فایل قالب در برنامه اصلی باز شد";
    public const string TemplateFieldCopied = "نام فیلد به‌صورت متن ساده در حافظه موقت کپی شد؛ آن را در فایل بازشده جای‌گذاری کنید";
    public const string InvalidPositiveNumber  = "مقدار باید عددی بزرگ‌تر از صفر باشد";
    public const string InvalidTemplateFieldRow = "ردیف سرستون باید عددی بزرگ‌تر از صفر باشد";
    public const string TemplateFieldRowBeforeData = "ردیف سرستون باید پیش از ردیف شروع داده باشد";
    public const string InvalidTemplateDataEnd = "آخرین ردیف ناحیه داده باید برابر یا بعد از ردیف شروع داده باشد";
    public const string DataRegionTooSmall = "ناحیه داده برای حداقل ردیف انتخاب‌شده جا ندارد";
    public const string CompanyNameField    = "نام شرکت";
    public const string CurrentTime         = "زمان فعلی";
    public const string EmployeeCountField  = "تعداد کارکنان";
    public const string SaveAndUseTemplate  = "ذخیره و استفاده از قالب";
    public const string TemplateFileRequired = "یک فایل قالب اکسل یا ورد با پسوند .xlsx، .doc یا .docx انتخاب کنید";
    public const string InvalidTemplateRows = "حداکثر ردیف باید بزرگ‌تر یا برابر حداقل ردیف باشد";

    // ═══════════════════════════════════════════════════════════
    //  IMPORT
    // ═══════════════════════════════════════════════════════════
    public const string SingleEmployee      = "یک کارمند";
    public const string ImportFromExcel     = "ورود از اکسل";
    public const string BrowseFile          = "انتخاب فایل";
    public const string NoFileSelected      = "فایلی انتخاب نشده";
    public const string ImportAllValid      = "ورود همه ردیف‌های معتبر";
    public const string ImportIssuesSaved   = "ردیف مشکل‌دار برای اصلاح ذخیره شد:";
    public const string CorrectionsPageTitle = "اصلاح ردیف‌های ذخیره‌شدهٔ اکسل";
    public const string CorrectionsPageHint = "این ردیف‌ها حتی پس از بستن برنامه باقی می‌مانند. خانه‌ها را می‌توانید خالی بگذارید؛ تا زمانی که خطا دارند وارد پایگاه داده نمی‌شوند.";
    public const string SavedRowsEmpty      = "ردیف ذخیره‌شده‌ای برای اصلاح وجود ندارد";
    public const string SaveCorrections     = "ذخیره تغییرات";
    public const string CorrectionsSaved    = "تغییرات در صف اصلاح ذخیره شد";
    public const string ImportCorrectedRows = "ورود ردیف‌های اصلاح‌شده";
    public const string DeleteSavedRow      = "حذف ردیف انتخاب‌شده";
    public const string DeleteSavedRowConfirm = "این ردیف از صف اصلاح حذف شود؟";
    public const string CorrectionsPageHintShort = "برای ورود، فقط ردیف‌های معتبر را انتخاب کنید.";
    public const string Worksheet           = "شیت";
    public const string DownloadTemplate    = "دانلود قالب";
    public const string AddToSystem         = "افزودن به سیستم";
    public const string ImportPageNote      = "افزودن کارمند به‌صورت تکی، یا ورود گروهی از فایل اکسل.";
    public const string ImportExcelNote     = "فایل .xlsx را انتخاب کنید؛ ردیف اول باید سرستون‌ها باشد. تاریخ را شمسی (۱۴۰۳/۰۷/۱۹) یا میلادی بنویسید؛ ردیف تکراری فقط بر اساس «کد ملی» شناخته می‌شود.";
    public const string SectionFile         = "فایل اکسل";
    public const string ExcelPreviewEmpty   = "برای دیدن ردیف‌ها یک فایل اکسل انتخاب کنید";
    public const string ImportColsNote      = "تیک هر ستون یعنی همان ستون خوانده و وارد سیستم شود.";
    public const string ExcelFileFilter     = "فایل اکسل (*.xlsx)|*.xlsx";
    public const string ImportTemplateFile  = "قالب-ورود-کارکنان.xlsx";
    public const string ImportSheetName     = "کارکنان";
    public const string ParseError          = "خطا در خواندن فایل";
    public const string SaveTemplateError   = "ذخیره قالب انجام نشد";

    // ── Employee-import template placeholders ──
    // Keep every token here rather than in an Excel writer. The text inside braces is derived
    // from the exact Persian caption that the import preview uses, so one edit here keeps the
    // downloaded template and the preview in lockstep.
    public const string ImportTemplatePlaceholderRow          = "{" + RowNum + "}";
    public const string ImportTemplatePlaceholderFirstName    = "{" + FirstName + "}";
    public const string ImportTemplatePlaceholderLastName     = "{" + LastName + "}";
    public const string ImportTemplatePlaceholderFatherName   = "{" + FatherName + "}";
    public const string ImportTemplatePlaceholderNationalCode = "{" + NationalCode + "}";
    public const string ImportTemplatePlaceholderPassport     = "{" + Passport + "}";
    public const string ImportTemplatePlaceholderBirthDate    = "{" + BirthDate + "}";
    public const string ImportTemplatePlaceholderPhone        = "{" + Phone + "}";
    public const string ImportTemplatePlaceholderDepartment   = "{" + Department + "}";
    public const string ImportTemplatePlaceholderPosition     = "{" + Position + "}";
    public const string ImportTemplatePlaceholderCompanyCode  = "{" + CompanyCode + "}";
    public const string ImportTemplatePlaceholderBankAccount  = "{" + BankAccount + "}";
    public const string ImportTemplatePlaceholderHireDate     = "{" + HireDate + "}";
    public const string ImportTemplatePlaceholderExitDate     = "{" + ExitDate + "}";
    public const string ImportTemplatePlaceholderEducation    = "{" + Education + "}";
    public const string ImportTemplatePlaceholderAcademicDegree = "{" + AcademicDegree + "}";
    public const string ImportTemplatePlaceholderMilitaryStatus = "{" + MilitaryStatus + "}";
    public const string ImportTemplatePlaceholderMilitaryExemption = "{" + MilitaryExemptionType + "}";
    public const string ImportTemplatePlaceholderMilitaryEnd  = "{" + MilitaryServiceEndDate + "}";
    public const string ImportTemplatePlaceholderAddress      = "{" + Address + "}";
    public const string ImportTemplatePlaceholderStatus       = "{" + Status + "}";

    /// <summary>
    /// Canonical columns for every employee-import template. Change the Persian labels or the
    /// placeholder tokens above in this file; both the downloadable template and the placeholder
    /// reader consume this one definition.
    /// </summary>
    public static readonly (string Field, string Label, string Placeholder)[] ImportTemplateColumns =
    [
        ("Row", RowNum, ImportTemplatePlaceholderRow),
        ("FirstName", FirstName, ImportTemplatePlaceholderFirstName),
        ("LastName", LastName, ImportTemplatePlaceholderLastName),
        ("FatherName", FatherName, ImportTemplatePlaceholderFatherName),
        ("NationalCode", NationalCode, ImportTemplatePlaceholderNationalCode),
        ("PassportNumber", Passport, ImportTemplatePlaceholderPassport),
        ("BirthDate", BirthDate, ImportTemplatePlaceholderBirthDate),
        ("Phone", Phone, ImportTemplatePlaceholderPhone),
        ("Department", Department, ImportTemplatePlaceholderDepartment),
        ("Position", Position, ImportTemplatePlaceholderPosition),
        ("CompanyCode", CompanyCode, ImportTemplatePlaceholderCompanyCode),
        ("BankAccount", BankAccount, ImportTemplatePlaceholderBankAccount),
        ("HireDate", HireDate, ImportTemplatePlaceholderHireDate),
        ("ExitDate", ExitDate, ImportTemplatePlaceholderExitDate),
        ("Education", Education, ImportTemplatePlaceholderEducation),
        ("AcademicDegree", AcademicDegree, ImportTemplatePlaceholderAcademicDegree),
        ("MilitaryServiceStatus", MilitaryStatus, ImportTemplatePlaceholderMilitaryStatus),
        ("MilitaryExemptionType", MilitaryExemptionType, ImportTemplatePlaceholderMilitaryExemption),
        ("MilitaryServiceEndDate", MilitaryServiceEndDate, ImportTemplatePlaceholderMilitaryEnd),
        ("Address", Address, ImportTemplatePlaceholderAddress),
        ("IsActive", Status, ImportTemplatePlaceholderStatus),
    ];

    // ═══════════════════════════════════════════════════════════
    //  SETTINGS
    // ═══════════════════════════════════════════════════════════
    public const string Settings            = "تنظیمات";
    public const string CompanyInfo         = "اطلاعات شرکت";
    public const string TemplateManagement  = "مدیریت قالب‌ها";
    public const string TemplateFolderPath  = "مسیر پوشه قالب‌ها";
    public const string Browse              = "انتخاب";
    public const string DatabaseConnection  = "اتصال پایگاه داده";
    public const string ConnectionString    = "رشته اتصال";
    public const string TestConnection      = "تست اتصال";
    public const string ConnectionSuccess   = "اتصال موفق!";
    public const string ConnectionFailed    = "اتصال ناموفق";
    public const string DemoMode            = "حالت آزمایشی (داده‌های حافظه)";
    public const string SqlMode             = "متصل به SQL Server";
    public const string WordTemplates       = "قالب‌های ورد (.doc و .docx)";
    public const string ExcelTemplates      = "قالب‌های اکسل (.xlsx)";
    public const string GenerateWordTpl     = "ساخت قالب ورد";
    public const string GenerateExcelEmpTpl = "ساخت قالب اکسل کارکنان";
    public const string GenerateExcelTimeTpl= "ساخت قالب اکسل حضور";
    public const string Refresh             = "بروزرسانی";
    public const string FolderUpdated       = "پوشه قالب‌ها تغییر کرد";

    // ── Root-only account administration ──
    public const string UserManagement       = "مدیریت کاربران و دسترسی‌ها";
    public const string UserManagementHint   = "فقط مدیر اصلی می‌تواند حساب محدود بسازد. نقش «مدیر» به‌تنهایی دسترسی کامل یا مدیریت کاربران نمی‌دهد.";
    public const string NewUser              = "کاربر جدید";
    public const string UserAccount          = "اطلاعات حساب";
    public const string UserFullName         = "نام کامل کاربر";
    public const string UserRole             = "نقش حساب";
    public const string RestrictedAdmin      = "مدیر محدود";
    public const string RegularUser          = "کاربر";
    public const string UserPermissions      = "دسترسی‌های مجاز";
    public const string DepartmentScope      = "دپارتمان‌های مجاز";
    public const string CreateUser           = "ساخت کاربر";
    public const string ExistingUsers        = "کاربران موجود";
    public const string UserCreated          = "کاربر با دسترسی انتخاب‌شده ساخته شد";
    public const string UserCreateFailed     = "ساخت کاربر انجام نشد؛ نام کاربری یکتا و اطلاعات الزامی را بررسی کنید";
    public const string EditUser             = "ویرایش حساب کاربر";
    public const string UserUpdated          = "اطلاعات حساب و دسترسی‌های کاربر به‌روزرسانی شد";
    public const string UserUpdateFailed     = "به‌روزرسانی حساب انجام نشد؛ اطلاعات و یکتای نام کاربری را بررسی کنید";
    public const string RootCannotEdit       = "حساب مدیر اصلی قابل ویرایش نیست";
    public const string OptionalPassword     = "رمز عبور جدید (اختیاری)";
    public const string OptionalPasswordHint = "برای حفظ رمز فعلی این فیلد را خالی بگذارید";
    public const string ApplyRolePermissions = "اعمال دسترسی‌های نقش";
    public const string AllDepartments       = "همه دپارتمان‌ها";
    public const string SelectAllPermissions = "همه دسترسی‌ها";
    public const string SelectAllDepartments = "همه دپارتمان‌ها";

    // ═══════════════════════════════════════════════════════════
    //  BACKUP
    // ═══════════════════════════════════════════════════════════
    public const string Backup              = "پشتیبان‌گیری";
    public const string BackupNow           = "پشتیبان‌گیری الان";
    public const string RestoreBackup       = "بازیابی";
    public const string BackupFolder        = "پوشه پشتیبان‌ها";
    public const string InvalidPath         = "مسیر معتبر نیست";
    public const string BackupHistory       = "تاریخچه پشتیبان‌ها";
    public const string BackupSuccess       = "پشتیبان‌گیری با موفقیت انجام شد";
    public const string RestoreSuccess      = "بازیابی با موفقیت انجام شد";
    public const string RestoreWarning      = "هشدار\u200F: تمام اطلاعات فعلی جایگزین می‌شود!";
    public const string BackupNotAvailable  = "پشتیبان‌گیری در حالت آزمایشی فعال نیست";
    public const string NoBackupsFound      = "پشتیبانی یافت نشد";
    public const string CleanOldBackups     = "پاکسازی نسخه‌های قدیمی";
    public const string KeepLast            = "نگه‌داشتن آخرین";

    // ═══════════════════════════════════════════════════════════
    //  IMPORT VALIDATION
    // ═══════════════════════════════════════════════════════════
    public const string ValidationErrors    = "خطاهای اعتبارسنجی";
    public const string RowNum              = "ردیف";
    public const string ErrorColumn         = "ستون / خطا";
    public const string ValidRows           = "ردیف‌های معتبر";
    public const string InvalidRows         = "ردیف‌های نامعتبر";
    public const string AlreadyExists       = "قبلاً وجود دارد";
    public const string ImportOnlyValid     = "فقط ردیف‌های معتبر وارد شوند";

    // ── Duplicate detection (national code only) ──
    public const string RowValid            = "معتبر";
    public const string RowInvalid          = "نامعتبر";
    public const string RowDuplicate        = "تکراری";
    public const string DuplicateInSystem   = "کد ملی در سیستم ثبت شده است";
    public const string DuplicateInFile     = "کد ملی در همین فایل تکراری است";
    public const string DuplicateRows       = "ردیف تکراری";
    public const string NoRowsInFile        = "هیچ ردیفی از فایل خوانده نشد";
    public const string SeeErrorColumn      = "علت هر ردیف در ستون آخر آمده است";
    public const string ShowOnlyDuplicates  = "فقط ردیف‌های تکراری";
    public const string ShowAllRows         = "همه ردیف‌ها";
    public const string NoDuplicates        = "هیچ ردیف تکراری‌ای نیست";
    public const string DuplicateByNC       = "تکراری بر اساس کد ملی";

    // ── Input placeholders ──
    public const string PlaceholderNC      = "۱۰ رقم";
    public const string PlaceholderPhone   = "۰۹۱۲۳۴۵۶۷۸۹";
    public const string PlaceholderBank    = "۲۴ رقم";
    public const string PlaceholderAddress = "نشانی کامل";
    public const string PlaceholderSearch  = "نام، کد ملی، شماره پرسنلی...";
    public const string PlaceholderUsername = "admin";
    public const string PlaceholderPassword = "••••••••";

    // ═══════════════════════════════════════════════════════════
    //  EXPORT DIALOG
    // ═══════════════════════════════════════════════════════════
    public const string ExportEmployeeData  = "خروجی اطلاعات کارکنان";
    public const string SelectColumns       = "ستون‌ها را انتخاب کنید";
    public const string SelectAll           = "انتخاب همه";
    public const string SelectNone          = "هیچ‌کدام";
    public const string ExportToExcel       = "خروجی اکسل";
    public const string ExportToPDF         = "خروجی PDF";
    public const string SelectOneColumn     = "حداقل یک ستون انتخاب کنید";

    // ── Time Export Dialog ──
    public const string ExportTimeReport    = "خروجی گزارش حضور و غیاب";
    public const string Mode                = "حالت";
    public const string SingleEmp           = "یک کارمند";
    public const string ByDepartment        = "بر اساس دپارتمان";
    public const string AllEmployees        = "همه کارکنان";
    public const string Employee            = "کارمند";
    public const string MergeSheetsOfFile     = "شیت‌های فایل انتخاب‌شده";
    public const string MergeColumnsPicker    = "انتخاب ستون‌ها";
    public const string MergeRowsPick         = "انتخاب سطرها";
    public const string MergeOutputTitle      = "ترکیب و ذخیره";
    public const string MergeAppend           = "افزودن به فایل موجود";
    public const string MergeBrowseBase       = "انتخاب فایل پایه";
    public const string MergeNoBase           = "فایل پایه انتخاب نشده است";
    public const string MergeBaseKeptNote     = "سطرهای فایل پایه دست‌نخورده می‌مانند؛ سطرهای جدید به آخر اضافه می‌شوند";
    public const string MergeNoSheetsSel      = "حداقل یک شیت را انتخاب کنید";
    public const string MergeNoColsSel        = "حداقل یک ستون را انتخاب کنید";
    public const string MergeNoRowsSel        = "هیچ سطری انتخاب نشده است";
    public const string MergePreviewStale     = "پیش‌نمایش قدیمی است — دکمه «پیش‌نمایش» را بزنید";
    public const string MergeRowUnit          = "سطر";
    public const string MergeInvert           = "معکوس";
    public const string ImportPickColumns     = "ستون‌های فایل";
    public const string ImportNeedNameCols    = "ستون «نام» یا «نام خانوادگی» باید انتخاب شود";
    public const string ColSearchLabel        = "جستجوی ستون\u200F:";
    public const string ColSearchPh           = "جستجوی ستون...";
    public const string ColFilterSel          = "تیک نتایج";
    public const string ColFilterDesel        = "حذف تیک نتایج";
    public const string ColCommonOnly         = "فقط مشترک‌ها";
    public const string RowFilterLabel        = "فیلتر سطرها\u200F:";
    public const string RowFilterAll          = "همه فایل‌ها";
    public const string RowSearchPh           = "جستجو در سطرها...";
    public const string RowFilterSel          = "تیک فیلترشده‌ها";
    public const string RowFilterDesel        = "حذف تیک فیلترشده‌ها";

    // ═══════════════════════════════════════════════════════════
    //  EXCEL MERGE
    // ═══════════════════════════════════════════════════════════
    public const string MergeExcel           = "ترکیب فایل‌های اکسل";
    public const string MergeExcelDesc       = "چند فایل اکسل را انتخاب کنید تا همه سطرها در یک فایل واحد ترکیب شوند";
    public const string MergeFiles           = "فایل‌های اکسل";
    public const string MergeFilesList         = "فایل‌ها";
    public const string AddFiles             = "افزودن فایل‌ها";
    public const string RemoveSelected       = "حذف انتخاب‌شده";
    public const string ClearAll             = "پاک کردن همه";
    public const string MoveUp               = "▲ بالا";
    public const string MoveDown             = "▼ پایین";
    public const string NoFilesAdded         = "هنوز فایلی اضافه نشده است";
    public const string MergeOptions         = "تنظیمات ترکیب";
    public const string ModeRowsOneSheet     = "ترکیب همه سطرها در یک شیت";
    public const string ModeRowsOneSheetDesc = "همه سطرها پشت سر هم در یک شیت";
    public const string ModeAllSheets        = "حفظ همه شیت‌ها در یک فایل";
    public const string ModeAllSheetsDesc    = "هر شیت با نام خودش کپی می‌شود";
    public const string HeaderOnlyOnce       = "سرستون فقط یک‌بار (از فایل اول)";
    public const string MatchByHeaderName    = "تطبیق ستون‌ها بر اساس نام سرستون";
    public const string ReadAllSheets        = "خواندن همه شیت‌های هر فایل (نه فقط شیت اول)";
    public const string AddSourceFileCol     = "افزودن ستون نام فایل منبع";
    public const string CopyFormatting       = "کپی قالب‌بندی (رنگ و فونت)";
    public const string OutputSheetName      = "نام شیت خروجی";
    public const string HeaderRowNum         = "شماره ردیف سرستون";
    public const string MergeHint            = "راهنما\u200F: اگر ستون‌ها جابه‌جا هستند، گزینه «تطبیق بر اساس نام» را روشن بگذارید.";
    public const string Preview              = "پیش‌نمایش";
    public const string MergeAndSave         = "ترکیب و ذخیره";
    public const string PreviewTitle         = "پیش‌نمایش نتیجه";
    public const string TotalRowsMerged      = "مجموع سطرها";
    public const string FilesCount           = "تعداد فایل‌ها";
    public const string SheetsCount          = "تعداد شیت‌ها";
    public const string SelectAtLeastOneFile = "حداقل یک فایل اکسل انتخاب کنید";
    public const string MergedSavedTo        = "فایل ترکیب‌شده ذخیره شد در\u200F:";
    public const string MergeFailed          = "ترکیب ناموفق بود";
    public const string SourceFile           = "فایل منبع";
    public const string MergeFileCol         = "فایل";
    public const string MergeSheetCol        = "شیت";

    // ═══════════════════════════════════════════════════════════
    //  ADDED STRINGS — all strings added in the production fixes
    //  (kept together at the end of this file so they are easy to find and edit)
    // ═══════════════════════════════════════════════════════════
    public const string ServerInstance          = "SQL Server محلی / اینستنس";
    public const string ServerInstanceHint      = "فقط نمونه‌های SQL Server روی همین کامپیوتر، مانند .\\SQLEXPRESS یا (localdb)\\MSSQLLocalDB";
    public const string SchemaIncomplete        = "ساختار دیتابیس کامل نیست؛ اسکریپت Database/09_ProductionFixes.sql را در SSMS اجرا کنید. مورد گمشده";
    public const string DeleteDeptWithEmployees = "این دپارتمان کارمند دارد؛ با حذف آن، کارمندانش بدون دپارتمان می‌شوند (حذف نمی‌شوند). ادامه می‌دهید؟";
    public const string DeleteButton            = "حذف انتخاب‌شده";
    public const string BackupBeforeExit        = "پشتیبان‌گیری قبل از خروج";
    public const string BackupBeforeExitHint    = "پیشنهاد می‌شود قبل از بستن برنامه از دیتابیس نسخه پشتیبان بگیرید تا در صورت بروز مشکل در دیتابیس، اطلاعات قابل برگشت باشد.";
    public const string BackupFileName          = "نام فایل پشتیبان";
    public const string BackupAndExit           = "پشتیبان‌گیری و خروج";
    public const string ExitWithoutBackup       = "خروج بدون پشتیبان";
    public const string BackupFailedExitAnyway  = "پشتیبان‌گیری انجام نشد. بدون پشتیبان خارج می‌شوید؟";
    public const string SheetIsDepartment       = "نام هر شیت به‌عنوان دپارتمان در نظر گرفته می‌شود و برای آن دپارتمان ساخته می‌شود";
    public const string ExcelBackup             = "بکاپ اکسل";
    public const string ExcelBackupAlso         = "بکاپ اکسل هم گرفته شود (یک شیت برای هر دپارتمان، در پوشه ExcelBackups کنار برنامه)";
    public const string ExcelBackupDone         = "بکاپ اکسل ذخیره شد";
    public const string ExcelSheetDeleted       = "کارکنان حذف‌شده";
    public const string ExcelSheetOrders        = "همه احکام";
    public const string ExcelSheetAttendance    = "همه حضور و غیاب‌ها";
    public const string ExcelSheetDepartments   = "فهرست دپارتمان‌ها";
    public const string ExcelSheetUsers         = "کاربران سیستم";
    public const string ExcelNoDepartment       = "بدون دپارتمان";
    public const string DeleteUser              = "حذف کاربر انتخاب‌شده";
    public const string ConfirmDeleteUser       = "این کاربر برای همیشه حذف شود؟ (احکام ساخته‌شده توسط او به نام مدیر اصلی منتقل می‌شود)";
    public const string UserDeleted             = "کاربر حذف شد";
    public const string RootCannotDelete        = "کاربر اصلی (admin) قابل حذف نیست";
    public const string UpdateDuplicates        = "کارمندانی که در سیستم هستند به‌روزرسانی شوند";
    public const string UpdatedRows             = "ردیف به‌روزرسانی شد";

    // ── Employee grid personalisation / export scope / import corrections ──
    public const string CustomizeColumns        = "ستون‌ها";
    public const string CustomizeColumnsTitle   = "شخصی‌سازی ستون‌های کارکنان";
    public const string CustomizeColumnsHint    = "ستون‌هایی را که می‌خواهید در جدول کارکنان دیده شوند انتخاب کنید. عرض و ترتیب ستون‌ها هم برای اجراهای بعدی ذخیره می‌شود.";
    public const string ExportScope             = "محدوده خروجی";
    public const string ExportCurrentList       = "فهرست فعلی (با فیلترهای صفحه)";
    public const string ExportOneDepartment     = "فقط یک دپارتمان";
    public const string ExportSelectedEmployees = "کارمندان انتخاب‌شده";
    public const string RequiredField           = "الزامی است";
    public const string CompanyCodeRequired     = "کد شرکت الزامی است";
    public const string PhoneInvalid            = "شماره تلفن معتبر نیست";
    public const string EditSavedRow            = "ویرایش ردیف انتخاب‌شده";
    public const string ExportSavedRows         = "خروجی ردیف‌های مشکل‌دار";
    public const string ExportSavedRowsTitle    = "خروجی اکسل ردیف‌های مشکل‌دار (هر شیت جدا)";
    public const string BulkCorrectionImport    = "ورود گروهی اصلاحات";
    public const string BulkCorrectionDone      = "ردیف اصلاح‌شده از فایل اعمال شد";
    public const string BulkCorrectionNone      = "هیچ ردیف منطبقی در فایل پیدا نشد";
    public const string SelectCorrectionFile    = "فایل اکسل اصلاح‌شده را انتخاب کنید";
    public const string CorrectionSheetRowHint  = "برای اصلاح گروهی، ردیف‌ها با نام شیت و شماره ردیف فایل خروجی تطبیق داده می‌شوند؛ ستون‌های وضعیت و خطا را تغییر ندهید.";

    // ── Search/duplicates, sheet picker, column placement, responsive shell ──
    public const string SearchCorrections       = "جستجو نام، نام خانوادگی یا کد ملی";
    public const string DuplicateWith           = "مشابه با کارمند";
    public const string SelectImportSheets      = "انتخاب شیت‌های ورود اطلاعات";
    public const string SelectImportSheetsHint  = "شیت‌هایی را انتخاب کنید که وارد سیستم شوند. نام هر شیت به‌عنوان دپارتمان در نظر گرفته می‌شود.";
    public const string SheetRows               = "ردیف داده";
    public const string NoSheetSelected         = "حداقل یک شیت را انتخاب کنید";
    public const string ColumnLayout            = "چیدمان ستون‌ها";
    public const string ColumnLayoutTitle       = "قرار دادن هر فیلد در ستون دلخواه";
    public const string ColumnLayoutHint        = "برای هر فیلد شماره ستون اکسل را وارد کنید؛ شماره‌ها نباید تکراری باشند. ستون‌های بدون فیلد خالی می‌مانند.";
    public const string ExcelColumnNumber       = "شماره ستون اکسل";
    public const string FieldName               = "فیلد";
    public const string ColumnLayoutInvalid     = "شماره ستون‌ها باید عددهای متفاوت و بزرگ‌تر از صفر باشند";
    public const string SelectFieldsFirst       = "اول حداقل یک فیلد را انتخاب کنید";

    // ── Bulk delete in the correction queue / auto-resolved rows ──
    public const string BulkDeleteSavedRows     = "حذف گروهی انتخاب‌شده‌ها";
    public const string ConfirmBulkDeleteRows   = "ردیف‌های تیک‌خورده برای همیشه از صف اصلاحات حذف شوند؟";
    public const string NoCheckedRows           = "هیچ ردیفی با تیک انتخاب نشده است";
    public const string AutoResolvedReady       = "ردیف به‌صورت خودکار بی‌مشکل و آماده ورود شد";
    public const string DeletedSavedRows        = "ردیف از صف اصلاحات حذف شد";

    // ── Departments without colour, bulk deletes, settings redesign, text fixes ──
    public const string DeptsNoteNoColor        = "ساختار سازمانی و سرپرست هر دپارتمان.";
    public const string DeleteDeptAskMembers    = "اعضای این دپارتمان چه شوند؟";
    public const string DeleteDeptAndMembers    = "دپارتمان و اعضایش حذف شوند";
    public const string DeleteDeptKeepMembers   = "فقط دپارتمان حذف شود؛ اعضا بدون دپارتمان بمانند";
    public const string DeptMembersDeleted      = "دپارتمان و اعضایش به حذف‌شده‌ها منتقل شدند";
    public const string DeptDeletedKeptMembers  = "دپارتمان حذف شد؛ اعضا بدون دپارتمان ماندند";
    public const string BulkDeleteEmployees     = "حذف گروهی انتخاب‌شده‌ها";
    public const string ConfirmBulkDeleteEmployees = "کارمندان تیک‌خورده به بخش حذف‌شده‌ها منتقل شوند؟";
    public const string EmployeesDeletedBulk    = "کارمند به حذف‌شده‌ها منتقل شد";
    public const string SettingsTitle           = "تنظیمات برنامه";
    public const string SettingsHint            = "اطلاعات شرکت، قالب‌ها، اتصال دیتابیس و حساب‌های کاربری را از این‌جا مدیریت کنید.";
    public const string CompanyNameLabel        = "نام شرکت";
    public const string AppVersionLabel         = "نسخه برنامه";
    public const string SettingsStatusReady     = "آماده";
    public const string TemplateFolderUpdated   = "پوشه قالب‌ها به‌روزرسانی شد";
    public const string ConnectedToSqlServer    = "متصل به SQL Server";
    public const string DemoModeActive          = "حالت آزمایشی (داده‌های نمونه) فعال است";
    public const string FailedPrefix            = "ناموفق";
    public const string WordTemplateGenerated   = "قالب Word ساخته شد";
    public const string EmployeeTemplateGenerated = "قالب اکسل کارمندان ساخته شد";
    public const string TimeTemplateGenerated   = "قالب اکسل حضور و غیاب ساخته شد";
    public const string SelectTemplateFolder    = "پوشه قالب‌ها را انتخاب کنید";

    // ── Modern Persian CRM dashboard / employee workspace ──
    public const string DashboardOverview       = "نمای کلی سازمان";
    public const string DashboardOverviewHint   = "خلاصه کارکنان، احکام و حضور در یک نگاه";
    public const string QuickActions            = "اقدام سریع";
    public const string EmployeesPageHint       = "جستجو، فیلتر و مدیریت پرونده کارکنان";

    // ── Bank account optional-but-24-digits / numeric company code ──
    public const string BankAccount24Digits     = "شماره حساب باید ۲۴ رقم باشد";
    public const string CompanyCodeNumeric      = "کد شرکت باید فقط عدد باشد";
}
