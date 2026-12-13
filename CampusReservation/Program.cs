// =====================================================================
//  Campus Facilities & Equipment Reservation System
//  نظام حجز مرافق وأدوات الحرم الجامعي - C# WinForms (.NET 10)
//
//  البرنامج كله في هذا الملف، ما عدا الأنماط الستة فكل نمط في ملف داخل مجلد Patterns:
//    1_Singleton.cs              DataStore            (البيانات المشتركة)
//    2_FactoryMethod.cs          ResourceCreator      (إنشاء الموارد بقواعدها)
//    3_Adapter.cs                CalendarAdapter      (التقويم الخارجي)
//    4_Observer.cs               SlotNotifier         (إبلاغ قائمة الانتظار)
//    5_State.cs                  حالات الحجز          (دورة حياة الحجز)
//    6_ChainOfResponsibility.cs  فحوصات الحجز
//
//  ترتيب هذا الملف:
//    الجزء 1: الكلاسات الأساسية (Models)
//    الجزء 2: خدمة الحجز والتقارير (BookingService)
//    الجزء 3: شاشة الدخول (LoginForm)
//    الجزء 4: الشاشة الرئيسية (MainForm)
//    الجزء 5: نقطة البداية (Main)
//
//  الأدوار:
//    Student (طالب)   : يحجز غرف المكتبة والملاعب فقط - حد أقصى ساعتان
//    Faculty (دكتور)  : يحجز المعامل والقاعات والأدوات - حد أقصى 4 ساعات
//    Staff   (موظف / معيد TA) : يحجز القاعات والأدوات، ويسجل الحضور/الغياب في مكتب الاستقبال
//                       (المعيدون Teaching Assistants يستخدمون دور Staff)
//    Admin   (أدمن)   : لا يحجز؛ يوافق/يرفض الطلبات ويدير كل شيء (الموارد، التقارير)
// =====================================================================
using System.ComponentModel;

namespace CampusReservation
{
    // =================================================================
    //  الجزء 1: الكلاسات الأساسية
    // =================================================================

    public enum Role { Student, Faculty, Staff, Admin }

    // المستخدم
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public Role Role { get; set; }
        public List<string> Trainings { get; set; } = new List<string>();      // الدورات التي أخذها
        public List<string> Notifications { get; } = new List<string>();       // صندوق الإشعارات

        // أقصى عدد ساعات للحجز الواحد حسب الدور
        public int MaxHours => Role == Role.Student ? 2 : 4;

        // اسم الدور للعرض: المعيد (TA) يستخدم دور Staff
        public string RoleLabel => Role == Role.Staff ? "Staff / TA" : Role.ToString();

        public override string ToString() => $"{Name}  ({RoleLabel})";
    }

    // أنواع الموارد
    public enum ResourceType { StudyRoom, SportsField, Lab, Hall, Equipment }

    // ---------------------------------------------------------------
    // المورد: الكلاس الأب لكل ما يمكن حجزه (هو الـ Product في Factory Method)
    // ---------------------------------------------------------------
    public abstract class Resource
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Building { get; set; }              // المبنى (التسلسل الهرمي: مبنى ← مورد)
        public int Capacity { get; set; }
        public List<string> Features { get; set; } = new List<string>();
        public string Owner { get; set; }                 // الجهة المالكة
        public int OpenHour { get; set; } = 8;            // ساعات التشغيل
        public int CloseHour { get; set; } = 20;
        public bool IsAccessible { get; set; } = true;    // مناسب لذوي الاحتياجات؟
        public DateTime? MaintenanceFrom { get; set; }    // فترة الصيانة (اختيارية)
        public DateTime? MaintenanceTo { get; set; }

        // قواعد الحجز (يضبطها الـ Creator في Factory Method)
        public List<Role> AllowedRoles { get; set; } = new List<Role>();
        public string RequiredTraining { get; set; }
        public bool RequiresApproval { get; set; }
        public bool RequiresSafetyReview { get; set; }

        public abstract ResourceType Type { get; }

        public bool IsUnderMaintenance(DateTime start, DateTime end) =>
            MaintenanceFrom != null && start < MaintenanceTo && end > MaintenanceFrom;

        // نص يشرح قاعدة الحجز
        // عدد الأماكن المتبقية في هذا الوقت:
        // المورد يقبل حجوزات متداخلة حتى تمتلئ سعته (Capacity)
        // ignore: حجز نتجاهله (عند التعديل لا نحسب الحجز نفسه)
        public int PlacesLeft(DateTime start, DateTime end, Reservation ignore = null)
        {
            int used = DataStore.Instance.Reservations
                .Count(x => x != ignore && x.Resource == this && x.State.IsActive && x.Overlaps(start, end));
            return Math.Max(0, Capacity - used);
        }

        public string Rule => RequiresSafetyReview ? "Safety review" : RequiresApproval ? "Needs approval" : "Instant";
    }

    public class StudyRoom : Resource { public override ResourceType Type => ResourceType.StudyRoom; }
    public class SportsField : Resource { public override ResourceType Type => ResourceType.SportsField; }
    public class Lab : Resource { public override ResourceType Type => ResourceType.Lab; }
    public class Hall : Resource { public override ResourceType Type => ResourceType.Hall; }
    public class Equipment : Resource { public override ResourceType Type => ResourceType.Equipment; }

    // ---------------------------------------------------------------
    // الحجز (هو الـ Context في نمط State)
    // ---------------------------------------------------------------
    public class Reservation
    {
        public int Id { get; set; }
        public User User { get; set; }
        public Resource Resource { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public IReservationState State { get; private set; }

        public string Status => State.Name;
        public double Hours => (End - Start).TotalHours;

        // الحالات تستدعي هذه الدالة للانتقال لحالة أخرى
        public void SetState(IReservationState s) => State = s;

        // الحجز لا يقرر بنفسه، بل "يفوّض" العملية للحالة الحالية
        public void Approve() => State.Approve(this);
        public void Reject() => State.Reject(this);
        public void Cancel() => State.Cancel(this);
        public void CheckIn() => State.CheckIn(this);
        public void NoShow() => State.NoShow(this);

        public bool Overlaps(DateTime start, DateTime end) => Start < end && End > start;
    }

    // حدث تقويم (الشكل الداخلي الذي يفهمه برنامجنا)
    public class CalendarEvent
    {
        public string Title { get; set; }
        public string ResourceName { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
    }

    // =================================================================
    //  الجزء 2: خدمة الحجز والتقارير
    //  هنا تتعاون الأنماط: Singleton للبيانات، Chain للفحص،
    //  State لتغيير الحالة، Observer للإبلاغ.
    // =================================================================
    public class BookingService
    {
        private readonly DataStore _store = DataStore.Instance;
        private readonly BookingHandler _checks;

        public BookingService()
        {
            // بناء سلسلة الفحوصات (Chain of Responsibility)
            _checks = new TimeCheck();
            _checks.SetNext(new RoleCheck())
                   .SetNext(new TrainingCheck())
                   .SetNext(new DurationCheck())
                   .SetNext(new HoursCheck())
                   .SetNext(new ConflictCheck());
        }

        // هل المورد متاح في هذا الوقت؟
        public bool IsFree(Resource r, DateTime start, DateTime end) =>
            !r.IsUnderMaintenance(start, end)
            && r.PlacesLeft(start, end) > 0
            && !_store.ExternalEvents.Any(e => e.ResourceName == r.Name && e.Start < end && e.End > start);

        // البحث: الموارد التي يسمح بها دور المستخدم + الفلاتر
        public List<Resource> Search(User user, ResourceType? type, int minCapacity, bool accessibleOnly, string feature)
        {
            return _store.Resources
                .Where(r => user.Role == Role.Admin || r.AllowedRoles.Contains(user.Role))
                .Where(r => type == null || r.Type == type)
                .Where(r => r.Capacity >= minCapacity)
                .Where(r => !accessibleOnly || r.IsAccessible)
                .Where(r => string.IsNullOrWhiteSpace(feature) || r.Features.Any(f => f.Contains(feature.Trim(), StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        // إنشاء حجز: فحص بالسلسلة، ثم اختيار الحالة الأولى
        public Reservation Book(User user, Resource res, DateTime start, DateTime end)
        {
            string error = _checks.Handle(new BookingRequest { User = user, Resource = res, Start = start, End = end });
            if (error != null) throw new InvalidOperationException(error);

            var r = new Reservation { Id = _store.NextReservationId(), User = user, Resource = res, Start = start, End = end };

            // حجز فوري أو بموافقة (نمط State)
            if (res.RequiresSafetyReview) r.SetState(new SafetyReviewState());
            else if (res.RequiresApproval) r.SetState(new PendingApprovalState());
            else r.SetState(new ConfirmedState());
            _store.Reservations.Add(r);

            // إذا كان المستخدم ينتظر هذا الموعد نحذفه من قائمة الانتظار
            foreach (var w in _store.Waitlist.Where(w => w.User == user && w.Resource == res && w.Start < end && w.End > start).ToList())
            {
                _store.Waitlist.Remove(w);
                _store.Notifier.Detach(w);
            }
            return r;
        }

        // تعديل وقت الحجز: نفس الفحوصات مع تجاهل الحجز نفسه
        public void Modify(Reservation r, DateTime start, DateTime end)
        {
            if (!(r.State is ConfirmedState || r.State is PendingApprovalState || r.State is SafetyReviewState))
                throw new InvalidOperationException($"Cannot modify a reservation that is '{r.Status}'.");
            string error = _checks.Handle(new BookingRequest { User = r.User, Resource = r.Resource, Start = start, End = end, Ignore = r });
            if (error != null) throw new InvalidOperationException(error);

            DateTime oldStart = r.Start, oldEnd = r.End;
            r.Start = start;
            r.End = end;
            _store.Notifier.Notify(r.Resource, oldStart, oldEnd);   // الوقت القديم أصبح متاحاً
        }

        // ينفذ أي تغيير حالة، وإذا تحرر الموعد يبلغ المراقبين (Observer)
        private void Change(Reservation r, Action<Reservation> action)
        {
            bool wasActive = r.State.IsActive;
            action(r);
            if (wasActive && !r.State.IsActive)
                _store.Notifier.Notify(r.Resource, r.Start, r.End);
        }

        public void Approve(Reservation r) => Change(r, x => x.Approve());
        public void Reject(Reservation r) => Change(r, x => x.Reject());
        public void Cancel(Reservation r) => Change(r, x => x.Cancel());
        public void CheckIn(Reservation r) => Change(r, x => x.CheckIn());
        public void NoShow(Reservation r) => Change(r, x => x.NoShow());

        // تحرير الحجوزات غير المستخدمة: مؤكد ومر على بدايته 15 دقيقة بدون حضور
        public int ReleaseUnused()
        {
            var late = _store.Reservations.Where(r => r.State is ConfirmedState && DateTime.Now > r.Start.AddMinutes(15)).ToList();
            foreach (var r in late) NoShow(r);
            return late.Count;
        }

        // الانضمام لقائمة الانتظار = تسجيل مراقب جديد (Observer)
        public void JoinWaitlist(User user, Resource res, DateTime start, DateTime end)
        {
            if (user.Role == Role.Admin) throw new InvalidOperationException("Admins do not book or wait for resources.");
            if (!res.AllowedRoles.Contains(user.Role)) throw new InvalidOperationException($"A {user.Role} cannot book '{res.Name}'.");
            if (_store.Waitlist.Any(w => w.User == user && w.Resource == res && w.Start == start))
                throw new InvalidOperationException("You are already on the waitlist for this slot.");
            var entry = new WaitlistEntry { User = user, Resource = res, Start = start, End = end };
            _store.Waitlist.Add(entry);
            _store.Notifier.Attach(entry);
        }

        // ------------------- التقارير -------------------

        // الجدول اليومي: الحجوزات النشطة + الأحداث المستوردة
        public object DailySchedule(DateTime day) =>
            _store.Reservations.Where(r => r.Start.Date == day.Date && r.State.IsActive)
                .Select(r => new { r.Start, Time = $"{r.Start:HH:mm}-{r.End:HH:mm}", Resource = r.Resource.Name, Who = r.User.Name, r.Status })
                .Concat(_store.ExternalEvents.Where(e => e.Start.Date == day.Date)
                .Select(e => new { e.Start, Time = $"{e.Start:HH:mm}-{e.End:HH:mm}", Resource = e.ResourceName, Who = e.Title, Status = "Imported event" }))
                .OrderBy(x => x.Start)
                .Select(x => new { x.Time, x.Resource, x.Who, x.Status })
                .ToList();

        // نسبة الاستخدام لكل مورد خلال 7 أيام قبل وبعد اليوم (ساعات محجوزة ÷ ساعات العمل × السعة)
        public object Utilization()
        {
            DateTime from = DateTime.Today.AddDays(-7), to = DateTime.Today.AddDays(7);
            int days = 15;
            return _store.Resources.Select(res =>
            {
                double booked = _store.Reservations
                    .Where(r => r.Resource == res && r.State.IsActive && r.Start.Date >= from && r.Start.Date <= to)
                    .Sum(r => r.Hours);
                double open = days * (res.CloseHour - res.OpenHour) * res.Capacity;   // ساعات الأماكن المتاحة
                return new { Resource = res.Name, Type = res.Type.ToString(), BookedHours = booked, OpenHours = open, Utilization = $"{booked / open:P0}" };
            }).OrderByDescending(x => x.BookedHours).ToList();
        }

        // الإلغاءات المتكررة وعدم الحضور لكل مستخدم
        public object Cancellations() =>
            _store.Reservations.GroupBy(r => r.User)
                .Select(g => new { User = g.Key.Name, Cancelled = g.Count(r => r.State is CancelledState), NoShows = g.Count(r => r.State is NoShowState) })
                .Where(x => x.Cancelled + x.NoShows > 0)
                .OrderByDescending(x => x.Cancelled + x.NoShows)
                .ToList();
    }

    // =================================================================
    //  الجزء 3: شاشة الدخول
    //  [DesignerCategory("Code")] تجعل Visual Studio يفتح الملف ككود
    //  لأن الواجهة مبنية بالكود وليس بالـ Designer.
    // =================================================================
    [DesignerCategory("Code")]
    public class LoginForm : Form
    {
        public User SelectedUser { get; private set; }

        public LoginForm()
        {
            Text = "Campus Reservation - Login";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            AutoSize = true;                                   // النافذة تأخذ حجم محتواها
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(20);

            var users = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
            users.Items.AddRange(DataStore.Instance.Users.ToArray());   // من الـ Singleton
            users.SelectedIndex = 0;

            var login = new Button { Text = "Login", AutoSize = true, Padding = new Padding(16, 4, 16, 4) };
            login.Click += (s, e) => { SelectedUser = (User)users.SelectedItem; DialogResult = DialogResult.OK; };
            AcceptButton = login;

            var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill };
            panel.Controls.Add(new Label { Text = "Campus Reservation System", Font = new Font("Segoe UI", 13, FontStyle.Bold), AutoSize = true });
            panel.Controls.Add(new Label { Text = "Log in as:", AutoSize = true, Margin = new Padding(3, 12, 3, 3) });
            panel.Controls.Add(users);
            panel.Controls.Add(login);
            var store = DataStore.Instance;
            panel.Controls.Add(new Label { AutoSize = true, ForeColor = Color.DimGray,
                Text = $"Data: {store.Users.Count} users, {store.Resources.Count} resources, {store.Reservations.Count} reservations" });
            Controls.Add(panel);
        }
    }

    // =================================================================
    //  الجزء 4: الشاشة الرئيسية
    //  التصميم بـ TableLayoutPanel و FlowLayoutPanel (بدون إحداثيات ثابتة)
    //  حتى لا يختفي أي زر مع تكبير الشاشة، والجداول لها شريط تمرير.
    //  التبويبات تظهر حسب الدور:
    //    Student/Faculty/Staff : Search & Book, My Reservations, Notifications, Calendar
    //    Staff                 : + Front Desk (حضور / غياب / تحرير)
    //    Admin                 : Requests, Front Desk, Users, Catalog, Calendar & Reports
    // =================================================================
    [DesignerCategory("Code")]
    public class MainForm : Form
    {
        private readonly User _user;
        private readonly DataStore _store = DataStore.Instance;            // Singleton
        private readonly BookingService _service = new BookingService();
        private readonly ICalendarService _calendar = new CalendarAdapter(); // Adapter
        private readonly ActivityLogObserver _logObserver;                 // Observer
        private readonly ListBox _log = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
        public bool LoggedOut { get; private set; }

        // عناصر البحث
        private ComboBox _type;
        private NumericUpDown _capacity, _from, _to;
        private CheckBox _accessible;
        private TextBox _feature;
        private DateTimePicker _date;
        private DataGridView _searchGrid;

        // جداول باقي التبويبات
        private DataGridView _myGrid, _requestsGrid, _deskGrid, _catalogGrid, _reportGrid, _usersGrid;
        private ListBox _notifications;
        private TabPage _notifPage;
        private DateTimePicker _reportDay;
        private TextBox _calendarText;

        // حقول الكتالوج
        private ComboBox _cType;
        private TextBox _cName, _cBuilding, _cOwner, _cFeatures, _cTraining;

        // حقول المستخدمين
        private TextBox _uName, _uTrainings;
        private ComboBox _uRole;
        private NumericUpDown _cCapacity, _cOpen, _cClose;
        private CheckBox _cAccessible, _cMaint;
        private DateTimePicker _cMaintFrom, _cMaintTo;

        public MainForm(User user)
        {
            _user = user;
            Text = $"Campus Reservation  -  {user.Name} ({user.RoleLabel})";
            Size = new Size(1150, 740);
            MinimumSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10f);

            // ----- التبويبات حسب الدور -----
            var tabs = new TabControl { Dock = DockStyle.Fill };
            if (user.Role != Role.Admin)
            {
                tabs.TabPages.Add(SearchTab());
                tabs.TabPages.Add(MyReservationsTab());
                tabs.TabPages.Add(NotificationsTab());
            }
            if (user.Role == Role.Admin) tabs.TabPages.Add(RequestsTab());
            if (user.Role == Role.Admin || user.Role == Role.Staff) tabs.TabPages.Add(FrontDeskTab());
            if (user.Role == Role.Admin) tabs.TabPages.Add(UsersTab());
            if (user.Role == Role.Admin) tabs.TabPages.Add(CatalogTab());
            tabs.TabPages.Add(CalendarTab());
            tabs.SelectedIndexChanged += (s, e) => RefreshAll();

            // ترتيب الإضافة مهم مع Dock: Fill أولاً ثم Bottom ثم Top
            Controls.Add(tabs);
            var logBox = new GroupBox { Text = "Activity Log", Dock = DockStyle.Bottom, Height = 110 };
            logBox.Controls.Add(_log);
            Controls.Add(logBox);
            Controls.Add(Header());

            // نمط Observer: سجل النشاط يراقب تحرير المواعيد
            _logObserver = new ActivityLogObserver(Log);
            _store.Notifier.Attach(_logObserver);
            FormClosed += (s, e) => { _store.Notifier.Detach(_logObserver); };

            Log(user.Role == Role.Admin
                ? $"Welcome {user.Name}. Admins add users and resources, and approve or reject requests. Admins do not book."
                : $"Welcome {user.Name}. You can book up to {user.MaxHours} hour(s) at a time.");
            Log($"Data loaded from DataStore (Singleton): {_store.Users.Count} users, {_store.Resources.Count} resources, {_store.Reservations.Count} reservations.");
            RefreshAll();
            Shown += (s, e) => RefreshAll();   // نحدّث الجداول مرة أخرى بعد ظهور النافذة

            if (user.Notifications.Count > 0)
                Shown += (s, e) => MessageBox.Show($"You have {user.Notifications.Count} new notification(s).", "Notifications");
        }

        // ------------------- دوال مساعدة للواجهة -------------------

        // صفحة = صفوف فوق بعض. الصف المعلَّم fill يأخذ المساحة الباقية
        private static TabPage Page(string title, params (Control c, bool fill)[] rows)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(8) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            int fills = Math.Max(1, rows.Count(r => r.fill));
            foreach (var row in rows)
            {
                t.RowStyles.Add(row.fill ? new RowStyle(SizeType.Percent, 100f / fills) : new RowStyle(SizeType.AutoSize));
                row.c.Dock = DockStyle.Fill;
                t.Controls.Add(row.c);
            }
            var page = new TabPage(title);
            page.Controls.Add(t);
            return page;
        }

        // سطر أفقي من العناصر (ينزل لسطر جديد تلقائياً إذا ضاقت النافذة)
        private static FlowLayoutPanel Row(params Control[] items)
        {
            var p = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
            foreach (var c in items)
            {
                c.Margin = c is Label ? new Padding(8, 8, 2, 0) : new Padding(0, 4, 8, 4);
                p.Controls.Add(c);
            }
            return p;
        }

        private static Label L(string text) => new Label { Text = text, AutoSize = true };

        private static Button B(string text, Action onClick, bool main = false)
        {
            var b = new Button { Text = text, AutoSize = true, Padding = new Padding(10, 3, 10, 3) };
            if (main) { b.BackColor = Color.FromArgb(32, 84, 147); b.ForeColor = Color.White; b.FlatStyle = FlatStyle.Flat; }
            b.Click += (s, e) => onClick();
            return b;
        }

        private static NumericUpDown N(int min, int max, int value) => new NumericUpDown { Minimum = min, Maximum = max, Value = value, Width = 65 };

        // جدول للقراءة فقط مع شريط تمرير أفقي ورأسي
        private static DataGridView Grid() => new DataGridView
        {
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells, ScrollBars = ScrollBars.Both,
            BackgroundColor = Color.White, MinimumSize = new Size(0, 150)
        };

        // عرض قائمة في جدول: نبني الأعمدة من خصائص العناصر ونضيف الصفوف بأنفسنا
        // (بدون DataBinding، حتى تظهر البيانات دائماً في كل الشاشات)
        private static void ShowRows(DataGridView g, object items)
        {
            var list = ((System.Collections.IEnumerable)items).Cast<object>().ToList();
            Type type = items.GetType().IsGenericType ? items.GetType().GetGenericArguments()[0] : typeof(object);
            if (type == typeof(object) && list.Count > 0) type = list[0].GetType();
            var props = type.GetProperties();

            g.DataSource = null;
            g.Rows.Clear();
            g.Columns.Clear();
            foreach (var prop in props) g.Columns.Add(prop.Name, prop.Name);
            foreach (var item in list) g.Rows.Add(props.Select(prop => prop.GetValue(item)).ToArray());
        }

        // رقم الصف المحدد في أي جدول (من عمود Id)
        private static int? SelectedId(DataGridView g) =>
            g.CurrentRow != null && g.Columns.Contains("Id") ? g.CurrentRow.Cells["Id"].Value as int? : null;

        private Reservation SelectedReservation(DataGridView g)
        {
            int? id = SelectedId(g);
            return id == null ? null : _store.Reservations.FirstOrDefault(r => r.Id == id);
        }

        private Resource SelectedResource(DataGridView g)
        {
            int? id = SelectedId(g);
            return id == null ? null : _store.Resources.FirstOrDefault(r => r.Id == id);
        }

        // تنفيذ عملية مع رسالة واضحة إذا رُفضت (بدل أن ينهار البرنامج)
        private void Try(Action action)
        {
            try { action(); RefreshAll(); }
            catch (Exception ex)
            {
                Log("Not allowed: " + ex.Message);
                MessageBox.Show(ex.Message, "Not allowed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // تنفيذ عملية على الحجز المحدد في جدول
        private void OnSelected(DataGridView g, Action<Reservation> action)
        {
            var r = SelectedReservation(g);
            if (r == null) { MessageBox.Show("Select a reservation first."); return; }
            Try(() => action(r));
        }

        private void Log(string msg) => _log.Items.Insert(0, $"[{DateTime.Now:HH:mm}] {msg}");

        private Control Header()
        {
            var h = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Color.FromArgb(32, 84, 147), Padding = new Padding(8, 4, 8, 4) };
            h.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            h.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            h.Controls.Add(new Label { Text = $"{_user.Name}  |  {_user.RoleLabel}", ForeColor = Color.White, Font = new Font("Segoe UI", 11, FontStyle.Bold), AutoSize = true, Anchor = AnchorStyles.Left });
            var logout = B("Logout", () => { LoggedOut = true; Close(); });
            logout.BackColor = Color.White;
            h.Controls.Add(logout);
            return h;
        }

        // تحديث كل الجداول بعد أي عملية
        private void RefreshAll()
        {
            if (_searchGrid != null) RefreshSearch();
            if (_myGrid != null)
                ShowRows(_myGrid, _store.Reservations.Where(r => r.User == _user).OrderByDescending(r => r.Start)
                    .Select(r => new { r.Id, Resource = r.Resource.Name, Date = r.Start.ToString("yyyy-MM-dd"), Time = $"{r.Start:HH:mm}-{r.End:HH:mm}", r.Status }).ToList());
            if (_notifications != null)
            {
                _notifications.Items.Clear();
                foreach (var n in Enumerable.Reverse(_user.Notifications)) _notifications.Items.Add(n);
                foreach (var w in _store.Waitlist.Where(w => w.User == _user))
                    _notifications.Items.Add($"(waiting) {w.Resource.Name}  {w.Start:yyyy-MM-dd HH:mm}-{w.End:HH:mm}");
                _notifPage.Text = _user.Notifications.Count > 0 ? $"Notifications ({_user.Notifications.Count})" : "Notifications";
            }
            if (_requestsGrid != null)
            {
                // الطلبات التي تحتاج قراراً أولاً، ثم الباقي
                var list = _store.Reservations.OrderBy(r => r.State is SafetyReviewState || r.State is PendingApprovalState ? 0 : 1).ThenBy(r => r.Start);
                ShowRows(_requestsGrid, list.Select(r => new { r.Id, User = r.User.Name, Role = r.User.RoleLabel, Resource = r.Resource.Name, Date = r.Start.ToString("yyyy-MM-dd"), Time = $"{r.Start:HH:mm}-{r.End:HH:mm}", r.Status }).ToList());
            }
            if (_deskGrid != null)
                ShowRows(_deskGrid, _store.Reservations.Where(r => r.Start.Date == DateTime.Today).OrderBy(r => r.Start)
                    .Select(r => new { r.Id, User = r.User.Name, Resource = r.Resource.Name, Time = $"{r.Start:HH:mm}-{r.End:HH:mm}", r.Status }).ToList());
            if (_usersGrid != null)
                ShowRows(_usersGrid, _store.Users.Select(u => new
                {
                    u.Id, u.Name, Role = u.RoleLabel, Trainings = string.Join(", ", u.Trainings),
                    MaxHours = u.Role == Role.Admin ? "-" : u.MaxHours.ToString()
                }).ToList());
            if (_catalogGrid != null)
                ShowRows(_catalogGrid, _store.Resources.Select(r => new
                {
                    r.Id, r.Name, Type = r.Type.ToString(), r.Building, r.Capacity, Features = string.Join(", ", r.Features), r.Owner,
                    Hours = $"{r.OpenHour}:00-{r.CloseHour}:00", Accessible = r.IsAccessible ? "Yes" : "No",
                    Maintenance = r.MaintenanceFrom == null ? "-" : $"{r.MaintenanceFrom:MM-dd HH:mm} to {r.MaintenanceTo:MM-dd HH:mm}",
                    WhoCanBook = string.Join(", ", r.AllowedRoles), Training = r.RequiredTraining ?? "-", r.Rule
                }).ToList());
        }

        // ================= تبويب: البحث والحجز =================
        private TabPage SearchTab()
        {
            _type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
            _type.Items.Add("All");
            // نعرض فقط الأنواع التي يسمح بها دور المستخدم
            foreach (var t in _store.Resources.Where(r => r.AllowedRoles.Contains(_user.Role)).Select(r => r.Type).Distinct())
                _type.Items.Add(t);
            _type.SelectedIndex = 0;
            _capacity = N(0, 500, 0);
            _accessible = new CheckBox { Text = "Accessible only", AutoSize = true };
            _feature = new TextBox { Width = 130, PlaceholderText = "e.g. Projector" };
            _date = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 125, Value = DateTime.Today.AddDays(1) };
            _from = N(0, 23, 10);
            _to = N(1, 24, 11);

            // ساعة النهاية دائماً بعد ساعة البداية
            _from.ValueChanged += (s, e) => { if (_to.Value <= _from.Value) _to.Value = Math.Min(24, _from.Value + 1); RefreshSearch(); };
            _to.ValueChanged += (s, e) => { if (_to.Value <= _from.Value) _from.Value = Math.Max(0, _to.Value - 1); RefreshSearch(); };
            _type.SelectedIndexChanged += (s, e) => RefreshSearch();
            _capacity.ValueChanged += (s, e) => RefreshSearch();
            _accessible.CheckedChanged += (s, e) => RefreshSearch();
            _feature.TextChanged += (s, e) => RefreshSearch();
            _date.ValueChanged += (s, e) => RefreshSearch();

            _searchGrid = Grid();
            _searchGrid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Book(); };

            return Page("Search & Book",
                (Row(L("Type:"), _type, L("Min capacity:"), _capacity, L("Equipment:"), _feature, _accessible), false),
                (Row(L("Date:"), _date, L("From:"), _from, L("To:"), _to), false),
                (_searchGrid, true),
                (Row(B("Book", Book, main: true), B("Join waitlist", JoinWaitlist),
                     L("Select a resource and press Book. Available shows the places left; if it shows 'Full', join the waitlist.")), false));
        }

        private (DateTime start, DateTime end) Slot() =>
            (_date.Value.Date.AddHours((double)_from.Value), _date.Value.Date.AddHours((double)_to.Value));

        private void RefreshSearch()
        {
            var (start, end) = Slot();
            ResourceType? type = _type.SelectedItem is ResourceType t ? t : null;
            ShowRows(_searchGrid, _service.Search(_user, type, (int)_capacity.Value, _accessible.Checked, _feature.Text)
                .Select(r => new
                {
                    r.Id, r.Name, Type = r.Type.ToString(), r.Building, r.Capacity,
                    Available = _service.IsFree(r, start, end) ? $"{r.PlacesLeft(start, end)}/{r.Capacity} left" : "Full",
                    r.Rule, Training = r.RequiredTraining ?? "-", Hours = $"{r.OpenHour}:00-{r.CloseHour}:00",
                    Equipment = string.Join(", ", r.Features), Accessible = r.IsAccessible ? "Yes" : "No", r.Owner
                }).ToList());
        }

        private void Book()
        {
            var res = SelectedResource(_searchGrid);
            if (res == null) { MessageBox.Show("Select a resource first."); return; }
            var (start, end) = Slot();
            Try(() =>
            {
                var r = _service.Book(_user, res, start, end);
                Log($"Booked {res.Name} {start:yyyy-MM-dd HH:mm}-{end:HH:mm}. Status: {r.Status}");
                MessageBox.Show($"{res.Name}\n{start:yyyy-MM-dd}  {start:HH:mm}-{end:HH:mm}\nStatus: {r.Status}", "Booked");
            });
        }

        private void JoinWaitlist()
        {
            var res = SelectedResource(_searchGrid);
            if (res == null) { MessageBox.Show("Select a resource first."); return; }
            var (start, end) = Slot();
            if (_service.IsFree(res, start, end)) { MessageBox.Show("This slot still has free places. Press Book instead."); return; }
            Try(() =>
            {
                _service.JoinWaitlist(_user, res, start, end);
                Log($"Joined the waitlist for {res.Name} {start:yyyy-MM-dd HH:mm}-{end:HH:mm}.");
            });
        }

        // ================= تبويب: حجوزاتي =================
        private TabPage MyReservationsTab()
        {
            _myGrid = Grid();
            return Page("My Reservations",
                (_myGrid, true),
                (Row(B("Cancel", () => OnSelected(_myGrid, r => { _service.Cancel(r); Log($"Cancelled {r.Resource.Name}."); })),
                     B("Check in", () => OnSelected(_myGrid, r => { _service.CheckIn(r); Log($"Checked in to {r.Resource.Name}."); })),
                     B("Modify: move to the time chosen in Search & Book", () => OnSelected(_myGrid, r =>
                     {
                         var (start, end) = Slot();
                         _service.Modify(r, start, end);
                         Log($"Moved {r.Resource.Name} to {start:yyyy-MM-dd HH:mm}-{end:HH:mm}.");
                     }))), false));
        }

        // ================= تبويب: الإشعارات =================
        private TabPage NotificationsTab()
        {
            _notifications = new ListBox { HorizontalScrollbar = true };
            _notifPage = Page("Notifications", (_notifications, true),
                (Row(B("Clear", () => { _user.Notifications.Clear(); RefreshAll(); })), false));
            return _notifPage;
        }

        // ================= تبويب: الطلبات (أدمن) =================
        private TabPage RequestsTab()
        {
            _requestsGrid = Grid();
            return Page("Requests",
                (L("Requests waiting for a decision are listed first (Safety Review = lab request)."), false),
                (_requestsGrid, true),
                (Row(B("Approve", () => OnSelected(_requestsGrid, r => { _service.Approve(r); Log($"Approved #{r.Id} ({r.Resource.Name})."); }), main: true),
                     B("Reject", () => OnSelected(_requestsGrid, r => { _service.Reject(r); Log($"Rejected #{r.Id} ({r.Resource.Name})."); })),
                     B("Cancel", () => OnSelected(_requestsGrid, r => { _service.Cancel(r); Log($"Cancelled #{r.Id} ({r.Resource.Name})."); }))), false));
        }

        // ================= تبويب: مكتب الاستقبال (موظف / أدمن) =================
        private TabPage FrontDeskTab()
        {
            _deskGrid = Grid();
            return Page("Front Desk",
                (L("Today's reservations. Record who arrived, who did not, and release unused bookings."), false),
                (_deskGrid, true),
                (Row(B("Record check-in", () => OnSelected(_deskGrid, r => { _service.CheckIn(r); Log($"{r.User.Name} checked in to {r.Resource.Name}."); }), main: true),
                     B("Record no-show", () => OnSelected(_deskGrid, r => { _service.NoShow(r); Log($"{r.User.Name} did not show up for {r.Resource.Name}."); })),
                     B("Release all unused", () => Try(() => Log($"Released {_service.ReleaseUnused()} unused reservation(s).")))), false));
        }

        // ================= تبويب: الكتالوج (أدمن) =================
        // ================= تبويب: المستخدمون (للأدمن فقط) =================
        // الأدمن يضيف المستخدمين ويحدد الدور والتدريبات التي أخذها كل واحد
        private TabPage UsersTab()
        {
            _usersGrid = Grid();
            _uName = new TextBox { Width = 160 };
            _uRole = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
            foreach (var r in Enum.GetValues<Role>()) _uRole.Items.Add(r);
            _uRole.SelectedIndex = 0;
            _uTrainings = new TextBox { Width = 220, PlaceholderText = "e.g. Lab Safety, 3D Printing" };

            // عند اختيار مستخدم نملأ الحقول للتعديل
            _usersGrid.SelectionChanged += (s, e) =>
            {
                var u = SelectedUser();
                if (u == null) return;
                _uName.Text = u.Name; _uRole.SelectedItem = u.Role; _uTrainings.Text = string.Join(", ", u.Trainings);
            };

            return Page("Users",
                (_usersGrid, true),
                (Row(L("Name:"), _uName, L("Role:"), _uRole, L("Trainings:"), _uTrainings), false),
                (Row(B("Add user", () => Try(AddUser), main: true), B("Update selected", () => Try(UpdateUser)),
                     L("Staff = staff and teaching assistants (TA). Faculty need 'Lab Safety' to book labs.")), false));
        }

        private User SelectedUser()
        {
            int? id = SelectedId(_usersGrid);
            return id == null ? null : _store.Users.FirstOrDefault(u => u.Id == id);
        }

        // قراءة التدريبات المكتوبة مفصولة بفواصل
        private List<string> TrainingsFromText() =>
            _uTrainings.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();

        private void AddUser()
        {
            string name = _uName.Text.Trim();
            if (name == "") throw new InvalidOperationException("Name is required.");
            if (_store.Users.Any(u => u.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A user with this name already exists.");
            var user = new User { Name = name, Role = (Role)_uRole.SelectedItem, Trainings = TrainingsFromText() };
            _store.AddUser(user);
            Log($"Added user {user.Name} ({user.RoleLabel}). Log out to log in as them.");
        }

        private void UpdateUser()
        {
            var u = SelectedUser() ?? throw new InvalidOperationException("Select a user first.");
            string name = _uName.Text.Trim();
            if (name == "") throw new InvalidOperationException("Name is required.");
            if (_store.Users.Any(x => x != u && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A user with this name already exists.");
            // لا نسمح للأدمن بتغيير دوره بنفسه حتى لا يبقى النظام بدون أدمن
            if (u == _user && (Role)_uRole.SelectedItem != Role.Admin)
                throw new InvalidOperationException("You cannot remove your own admin role.");
            u.Name = name;
            u.Role = (Role)_uRole.SelectedItem;
            u.Trainings = TrainingsFromText();
            Log($"Updated user {u.Name} ({u.RoleLabel}).");
        }

        private TabPage CatalogTab()
        {
            _catalogGrid = Grid();
            _cType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
            foreach (var t in Enum.GetValues<ResourceType>()) _cType.Items.Add(t);
            _cType.SelectedIndex = 0;
            _cName = new TextBox { Width = 160 };
            _cBuilding = new TextBox { Width = 160 };
            _cCapacity = N(1, 500, 10);
            _cOwner = new TextBox { Width = 140 };
            _cFeatures = new TextBox { Width = 220, PlaceholderText = "e.g. Projector, PCs" };
            _cTraining = new TextBox { Width = 140, PlaceholderText = "e.g. 3D Printing" };
            _cOpen = N(0, 23, 8);
            _cClose = N(1, 24, 20);
            _cAccessible = new CheckBox { Text = "Accessible", AutoSize = true, Checked = true };
            _cMaint = new CheckBox { Text = "Maintenance from", AutoSize = true };
            _cMaintFrom = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd HH:00", Width = 160 };
            _cMaintTo = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd HH:00", Width = 160 };

            // عند اختيار مورد نملأ الحقول ببياناته للتعديل
            _catalogGrid.SelectionChanged += (s, e) =>
            {
                var r = SelectedResource(_catalogGrid);
                if (r == null) return;
                _cType.SelectedItem = r.Type; _cName.Text = r.Name; _cBuilding.Text = r.Building;
                _cCapacity.Value = Math.Clamp(r.Capacity, 1, 500); _cOwner.Text = r.Owner;
                _cFeatures.Text = string.Join(", ", r.Features); _cOpen.Value = r.OpenHour; _cClose.Value = r.CloseHour;
                _cTraining.Text = r.RequiredTraining ?? "";
                _cAccessible.Checked = r.IsAccessible; _cMaint.Checked = r.MaintenanceFrom != null;
                if (r.MaintenanceFrom != null) { _cMaintFrom.Value = r.MaintenanceFrom.Value; _cMaintTo.Value = r.MaintenanceTo.Value; }
            };

            return Page("Catalog",
                (_catalogGrid, true),
                (Row(L("Type:"), _cType, L("Name:"), _cName, L("Building:"), _cBuilding, L("Capacity:"), _cCapacity, L("Owner:"), _cOwner), false),
                (Row(L("Features:"), _cFeatures, L("Open:"), _cOpen, L("Close:"), _cClose, _cAccessible), false),
                (Row(L("Training required:"), _cTraining, L("(empty = the type's default; labs need Lab Safety)")), false),
                (Row(_cMaint, _cMaintFrom, L("to"), _cMaintTo), false),
                (Row(B("Add new", () => Try(AddResource), main: true), B("Update selected", () => Try(UpdateResource)),
                     L("Add uses the type's Creator (Factory Method) to set who can book and the rules.")), false));
        }

        // إضافة مورد بنمط Factory Method: الـ Creator ينشئ النوع الصحيح بقواعده
        private void AddResource()
        {
            if (_cName.Text.Trim() == "" || _cBuilding.Text.Trim() == "") throw new InvalidOperationException("Name and building are required.");
            if (_store.Resources.Any(x => x.Name.Equals(_cName.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A resource with this name already exists.");
            var creator = ResourceCreator.For((ResourceType)_cType.SelectedItem);
            var r = creator.Create(_cName.Text.Trim(), _cBuilding.Text.Trim(), (int)_cCapacity.Value, _cOwner.Text.Trim());
            ApplyFields(r);
            // إذا كتب الأدمن تدريباً مطلوباً نستخدمه، وإلا يبقى الافتراضي من الـ Creator
            if (_cTraining.Text.Trim() != "") r.RequiredTraining = _cTraining.Text.Trim();
            _store.AddResource(r);
            Log($"Added {r.Name} using {creator.GetType().Name}: who can book = {string.Join(", ", r.AllowedRoles)}, rule = {r.Rule}.");
        }

        // تعديل المورد المحدد
        private void UpdateResource()
        {
            var r = SelectedResource(_catalogGrid) ?? throw new InvalidOperationException("Select a resource first.");
            r.Name = _cName.Text.Trim();
            r.Building = _cBuilding.Text.Trim();
            r.Capacity = (int)_cCapacity.Value;
            r.Owner = _cOwner.Text.Trim();
            r.Features.Clear();
            ApplyFields(r);
            r.RequiredTraining = _cTraining.Text.Trim() == "" ? null : _cTraining.Text.Trim();
            Log($"Updated {r.Name}.");
        }

        // الحقول المشتركة بين الإضافة والتعديل
        private void ApplyFields(Resource r)
        {
            if (_cClose.Value <= _cOpen.Value) throw new InvalidOperationException("Close hour must be after open hour.");
            foreach (var f in _cFeatures.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (!r.Features.Contains(f)) r.Features.Add(f);
            r.OpenHour = (int)_cOpen.Value;
            r.CloseHour = (int)_cClose.Value;
            r.IsAccessible = _cAccessible.Checked;
            if (_cMaint.Checked && _cMaintTo.Value <= _cMaintFrom.Value) throw new InvalidOperationException("Maintenance end must be after its start.");
            r.MaintenanceFrom = _cMaint.Checked ? _cMaintFrom.Value : null;
            r.MaintenanceTo = _cMaint.Checked ? _cMaintTo.Value : null;
        }

        // ================= تبويب: التقويم والتقارير =================
        private TabPage CalendarTab()
        {
            _reportGrid = Grid();
            _reportDay = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 125, Value = DateTime.Today.AddDays(1) };
            DateTime d = DateTime.Today.AddDays(1);
            _calendarText = new TextBox
            {
                Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 10f), Height = 110,
                Text = "# yyyyMMdd;HHmm;minutes;title;resource" + Environment.NewLine + $"{d:yyyyMMdd};1400;120;Department Seminar;Lecture Hall H1"
            };

            var reportRow = Row(L("Day:"), _reportDay, B("Show daily schedule", () => ShowRows(_reportGrid, _service.DailySchedule(_reportDay.Value))));
            var calRow = Row(B("Export my reservations", ExportCalendar));
            if (_user.Role == Role.Admin)
            {
                // الأدمن فقط: الاستيراد وتقارير الطلب
                reportRow.Controls.Add(B("Utilization report", () => ShowRows(_reportGrid, _service.Utilization())));
                reportRow.Controls.Add(B("Frequent cancellations", () => ShowRows(_reportGrid, _service.Cancellations())));
                calRow.Controls.Add(B("Import events", () => Try(ImportCalendar), main: true));
            }
            ShowRows(_reportGrid, _service.DailySchedule(_reportDay.Value));

            return Page(_user.Role == Role.Admin ? "Calendar & Reports" : "Calendar",
                (reportRow, false), (_reportGrid, true),
                (L("External calendar text (one event per line):"), false), (_calendarText, true), (calRow, false));
        }

        // الاستيراد عبر نمط Adapter: الواجهة لا تعرف صيغة التقويم الخارجي
        private void ImportCalendar()
        {
            var events = _calendar.Import(_calendarText.Text);
            _store.ExternalEvents.AddRange(events);
            Log($"Imported {events.Count} event(s) through the CalendarAdapter. Those slots are now blocked.");
            ShowRows(_reportGrid, _service.DailySchedule(_reportDay.Value));
        }

        // التصدير: حجوزاتي النشطة (أو كل الحجوزات للأدمن) بصيغة التقويم الخارجي
        private void ExportCalendar()
        {
            var events = _store.Reservations.Where(r => r.State.IsActive && (_user.Role == Role.Admin || r.User == _user))
                .Select(r => new CalendarEvent { Title = $"{r.User.Name} #{r.Id}", ResourceName = r.Resource.Name, Start = r.Start, End = r.End });
            _calendarText.Text = _calendar.Export(events);
            Log("Exported reservations to the external calendar format.");
        }
    }

    // =================================================================
    //  الجزء 5: نقطة البداية
    // =================================================================
    internal static class Program
    {
        [STAThread]   // مطلوبة لتطبيقات WinForms
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            // حلقة الدخول: شاشة الدخول ← الشاشة الرئيسية ← (Logout) ← شاشة الدخول
            while (true)
            {
                using var login = new LoginForm();
                if (login.ShowDialog() != DialogResult.OK) break;

                using var main = new MainForm(login.SelectedUser);
                Application.Run(main);
                if (!main.LoggedOut) break;
            }
        }
    }
}
