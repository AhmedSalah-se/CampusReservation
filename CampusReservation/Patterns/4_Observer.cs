namespace CampusReservation
{
    // ===================================================================
    // النمط 4: Observer  (نمط سلوكي - Behavioral)
    // ===================================================================
    // المشكلة:
    //   عندما يُلغى حجز أو يُرفض أو يُسجَّل No-Show يصبح الموعد متاحاً،
    //   ويجب إبلاغ كل من ينتظر هذا المورد (قائمة الانتظار) + سجل النشاط،
    //   بدون أن يعرف كود الإلغاء من هم هؤلاء.
    //
    // الحل:
    //   - SlotNotifier (Subject): يحتفظ بقائمة مراقبين ويبلغهم.
    //   - ISlotObserver (Observer): واجهة لكل من يريد أن يعرف.
    //   - WaitlistEntry: مراقب يضيف إشعاراً للمستخدم إذا كان الموعد هو ما ينتظره،
//     وكان مؤهلاً، والموعد فارغ فعلاً، مع ترتيبه في الطابور (الأسبق أولاً).
    //   - ActivityLogObserver: مراقب يكتب سطراً في سجل النشاط بالشاشة.
    // ===================================================================

    public interface ISlotObserver
    {
        void OnSlotReleased(Resource resource, DateTime start, DateTime end);
    }

    // الموضوع
    public class SlotNotifier
    {
        private readonly List<ISlotObserver> _observers = new List<ISlotObserver>();

        public void Attach(ISlotObserver o) { if (!_observers.Contains(o)) _observers.Add(o); }
        public void Detach(ISlotObserver o) => _observers.Remove(o);

        // نأخذ نسخة من القائمة (ToList) لأن مراقباً قد يُحذف أثناء التنفيذ
        public void Notify(Resource resource, DateTime start, DateTime end)
        {
            foreach (var o in _observers.ToList())
                o.OnSlotReleased(resource, start, end);
        }
    }

    // مراقب 1: طلب في قائمة الانتظار
    public class WaitlistEntry : ISlotObserver
    {
        public User User { get; set; }
        public Resource Resource { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }

        public void OnSlotReleased(Resource resource, DateTime start, DateTime end)
        {
            // 1) نهتم فقط إذا كان نفس المورد والوقت يتقاطع مع ما ننتظره
            if (resource != Resource || !(start < End && end > Start)) return;

            // 2) هل المستخدم ما زال مؤهلاً؟ (دوره مسموح له + لديه التدريب المطلوب)
            bool eligible = Resource.AllowedRoles.Contains(User.Role)
                && (string.IsNullOrEmpty(Resource.RequiredTraining) || User.Trainings.Contains(Resource.RequiredTraining));
            if (!eligible) return;

            // 3) هل أصبح في الموعد مكان فارغ فعلاً؟ (قد تكون السعة ما زالت ممتلئة)
            var store = DataStore.Instance;
            if (Resource.PlacesLeft(Start, End) == 0) return;

            // 4) العدالة: ترتيب المستخدم في الطابور حسب وقت الانضمام (الأسبق أولاً)
            int position = store.Waitlist
                .Where(w => w.Resource == Resource && w.Start < End && w.End > Start)
                .ToList().IndexOf(this) + 1;

            User.Notifications.Add($"[{DateTime.Now:HH:mm}] '{resource.Name}' has a free place on {Start:yyyy-MM-dd} {Start:HH:mm}-{End:HH:mm}. " +
                                   $"You are #{position} in the waitlist (first come, first served). Book it now!");
        }
    }

    // مراقب 2: سجل النشاط في الشاشة (نمرر له دالة الكتابة حتى لا يعتمد على WinForms)
    public class ActivityLogObserver : ISlotObserver
    {
        private readonly Action<string> _write;
        public ActivityLogObserver(Action<string> write) => _write = write;

        public void OnSlotReleased(Resource resource, DateTime start, DateTime end) =>
            _write($"Slot released: {resource.Name} {start:yyyy-MM-dd HH:mm}-{end:HH:mm}. Waitlist notified.");
    }
}
