namespace CampusReservation
{
    // ===================================================================
    // النمط 1: Singleton  (نمط إنشائي - Creational)
    // ===================================================================
    // المشكلة:
    //   كل الشاشات والخدمات تحتاج نفس البيانات (المستخدمين، الموارد، الحجوزات،
    //   قائمة الانتظار). لو كل جزء عمل نسخة خاصة به ستختلف البيانات بينهم.
    //
    // الحل:
    //   كلاس DataStore له نسخة واحدة فقط في البرنامج كله:
    //     - الـ Constructor خاص (private) => لا أحد يستطيع كتابة new DataStore()
    //     - الوصول فقط عن طريق DataStore.Instance
    //     - Lazy<T> تنشئ النسخة عند أول استخدام، وهي آمنة مع تعدد الخيوط.
    //
    // البيانات في الذاكرة فقط، ويملؤها الـ Constructor ببيانات تجريبية
    // (المستخدمون والموارد وبعض الحجوزات) عند أول استخدام.
    // الأدمن يقدر يضيف مستخدمين وموارد أكثر من تبويب Users و Catalog.
    // ===================================================================
    public sealed class DataStore
    {
        // النسخة الوحيدة
        private static readonly Lazy<DataStore> _instance = new Lazy<DataStore>(() => new DataStore());

        // نقطة الوصول الوحيدة من أي مكان في البرنامج
        public static DataStore Instance => _instance.Value;

        // ---------------- البيانات المشتركة ----------------
        public List<User> Users { get; } = new List<User>();
        public List<Resource> Resources { get; } = new List<Resource>();
        public List<Reservation> Reservations { get; } = new List<Reservation>();
        public List<WaitlistEntry> Waitlist { get; } = new List<WaitlistEntry>();
        public List<CalendarEvent> ExternalEvents { get; } = new List<CalendarEvent>();

        // "الموضوع" الخاص بنمط Observer، مشترك للجميع
        public SlotNotifier Notifier { get; } = new SlotNotifier();

        private int _nextUserId = 1;
        private int _nextResourceId = 1;
        private int _nextReservationId = 1;

        // Constructor خاص => لا يمكن إنشاء نسخة ثانية من الخارج
        private DataStore()
        {
            Seed();
        }

        // إضافة مستخدم جديد مع رقم تلقائي (يستخدمها الأدمن من تبويب Users)
        public void AddUser(User u)
        {
            u.Id = _nextUserId++;
            Users.Add(u);
        }

        // إضافة مورد جديد مع رقم تلقائي
        public void AddResource(Resource r)
        {
            r.Id = _nextResourceId++;
            Resources.Add(r);
        }

        // رقم الحجز الجديد
        public int NextReservationId() => _nextReservationId++;

        // ---------------- البيانات التجريبية ----------------
        private void Seed()
        {
            // ----- المستخدمون -----
            AddUser(new User { Name = "Ali", Role = Role.Admin });
            AddUser(new User { Name = "ZIAD", Role = Role.Student });
            AddUser(new User { Name = "Ahmed", Role = Role.Student });
            AddUser(new User { Name = "Dr. Marco", Role = Role.Faculty, Trainings = { "Lab Safety" } });
            AddUser(new User { Name = "huessin", Role = Role.Staff });       // Staff / TA

            // ----- الموارد: نستخدم نمط Factory Method لإنشائها -----
            var study = new StudyRoomCreator();
            var sports = new SportsFieldCreator();
            var lab = new LabCreator();
            var hall = new HallCreator();
            var equip = new EquipmentCreator();

            AddResource(study.Create("Study Room A1", "Library", 4, "Library"));
            var a2 = study.Create("Study Room A2", "Library", 8, "Library");
            a2.Features.Add("Smart TV");
            a2.IsAccessible = false;                         // غير مهيأة لذوي الاحتياجات
            AddResource(a2);
            AddResource(sports.Create("Football Field", "Sports Complex", 22, "Sports Dept"));
            AddResource(sports.Create("Squash Court", "Sports Complex", 1, "Sports Dept"));   // سعة 1 لتجربة قائمة الانتظار

            AddResource(lab.Create("Chemistry Lab", "Science Building", 20, "Chemistry Dept"));
            var compLab = lab.Create("Computer Lab", "Engineering Building", 30, "CS Dept");
            compLab.Features.Add("Projector");
            AddResource(compLab);

            AddResource(hall.Create("Lecture Hall H1", "Main Building", 120, "Administration"));
            var h2 = hall.Create("Meeting Hall H2", "Engineering Building", 25, "Engineering Dept");
            h2.MaintenanceFrom = DateTime.Today.AddDays(1).AddHours(10);   // صيانة غداً 10 - 14
            h2.MaintenanceTo = DateTime.Today.AddDays(1).AddHours(14);
            AddResource(h2);

            var projector = equip.Create("Portable Projector", "Library", 1, "IT Services");
            projector.Features.Add("HDMI");
            AddResource(projector);
            var printer = equip.Create("3D Printer", "Engineering Building", 1, "Engineering Dept");
            printer.RequiredTraining = "3D Printing";        // د. ماركو لم يأخذ هذا التدريب
            AddResource(printer);

            // ----- حجوزات تجريبية توضح كل الحالات -----
            User U(string name) => Users.First(u => u.Name == name);
            Resource R(string name) => Resources.First(r => r.Name == name);
            DateTime now = DateTime.Now;
            DateTime thisHour = now.Date.AddHours(now.Hour);
            DateTime tomorrow = DateTime.Today.AddDays(1);

            // زياد: حجز مؤكد الآن => جرّب Check-In
            Add(U("ZIAD"), R("Study Room A1"), thisHour, thisHour.AddHours(1), new ConfirmedState());
            // أحمد: حجز مؤكد بدأ من ساعتين ولم يحضر => جرّب Release unused
            Add(U("Ahmed"), R("Study Room A2"), thisHour.AddHours(-2), thisHour.AddHours(-1), new ConfirmedState());
            // أحمد: ملعب الاسكواش (سعة 1) غداً => ممتلئ، جرّب قائمة الانتظار (زياد ينتظر، أحمد يلغي)
            Add(U("Ahmed"), R("Squash Court"), tomorrow.AddHours(16), tomorrow.AddHours(18), new ConfirmedState());
            // د. ماركو: معمل الكيمياء ينتظر مراجعة السلامة من الأدمن
            Add(U("Dr. Marco"), R("Chemistry Lab"), tomorrow.AddHours(10), tomorrow.AddHours(12), new SafetyReviewState());
            // د. ماركو: القاعة تنتظر موافقة الأدمن
            Add(U("Dr. Marco"), R("Lecture Hall H1"), tomorrow.AddHours(9), tomorrow.AddHours(11), new PendingApprovalState());
            // حجوزات ملغاة => تظهر في تقرير الإلغاءات المتكررة
            Add(U("Ahmed"), R("Football Field"), tomorrow.AddHours(12), tomorrow.AddHours(13), new CancelledState());
            Add(U("Ahmed"), R("Study Room A1"), tomorrow.AddHours(18), tomorrow.AddHours(19), new CancelledState());
        }

        private void Add(User u, Resource r, DateTime start, DateTime end, IReservationState state)
        {
            var res = new Reservation { Id = NextReservationId(), User = u, Resource = r, Start = start, End = end };
            res.SetState(state);
            Reservations.Add(res);
        }
    }
}
