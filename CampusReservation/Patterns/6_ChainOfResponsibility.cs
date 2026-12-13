namespace CampusReservation
{
    // ===================================================================
    // النمط 6: Chain of Responsibility  (نمط سلوكي - Behavioral)
    // ===================================================================
    // المشكلة:
    //   قبل قبول أي حجز يجب عمل عدة فحوصات مستقلة:
    //     1) الوقت صحيح؟            2) الدور مسموح له؟ (الأدمن لا يحجز)
    //     3) أخذ التدريب المطلوب؟    4) المدة ضمن حد دوره؟
    //     5) ضمن ساعات العمل وليس صيانة؟   6) لا يوجد تعارض؟
    //   دالة واحدة لكل هذا ستكون ضخمة وصعبة التعديل.
    //
    // الحل:
    //   كل فحص "حلقة" مستقلة. إذا فشل يرجع رسالة الخطأ، وإذا نجح يمرر
    //   الطلب للحلقة التالية. يمكن إضافة فحص جديد بدون لمس الباقي.
    //
    // المشاركون:
    //   Handler          = BookingHandler
    //   ConcreteHandlers = TimeCheck, RoleCheck, TrainingCheck, DurationCheck, HoursCheck, ConflictCheck
    //   Client           = BookingService (يبني السلسلة في Program.cs)
    // ===================================================================

    // الطلب الذي يمر على السلسلة
    public class BookingRequest
    {
        public User User;
        public Resource Resource;
        public DateTime Start, End;
        public Reservation Ignore;   // عند التعديل: نتجاهل الحجز القديم نفسه في فحص التعارض
    }

    public abstract class BookingHandler
    {
        private BookingHandler _next;

        // تربط الحلقة التالية وترجعها: a.SetNext(b).SetNext(c)
        public BookingHandler SetNext(BookingHandler next) { _next = next; return next; }

        // ترجع null إذا نجحت كل الفحوصات، أو رسالة أول خطأ
        public virtual string Handle(BookingRequest r) => _next?.Handle(r);
    }

    // 1) الوقت صحيح
    public class TimeCheck : BookingHandler
    {
        public override string Handle(BookingRequest r)
        {
            if (r.End <= r.Start) return "End time must be after start time.";
            if (r.Start < DateTime.Now.AddMinutes(-1)) return "You cannot book a time in the past.";
            return base.Handle(r);
        }
    }

    // 2) صلاحية الدور
    public class RoleCheck : BookingHandler
    {
        public override string Handle(BookingRequest r)
        {
            if (r.User.Role == Role.Admin) return "Admins do not book. They approve or reject requests.";
            if (!r.Resource.AllowedRoles.Contains(r.User.Role))
                return $"A {r.User.Role} cannot book a {r.Resource.Type} ('{r.Resource.Name}').";
            return base.Handle(r);
        }
    }

    // 3) التدريب المطلوب
    public class TrainingCheck : BookingHandler
    {
        public override string Handle(BookingRequest r)
        {
            string need = r.Resource.RequiredTraining;
            if (!string.IsNullOrEmpty(need) && !r.User.Trainings.Contains(need))
                return $"'{r.Resource.Name}' requires the '{need}' training first.";
            return base.Handle(r);
        }
    }

    // 4) الحد الأقصى للمدة حسب الدور
    public class DurationCheck : BookingHandler
    {
        public override string Handle(BookingRequest r)
        {
            if ((r.End - r.Start).TotalHours > r.User.MaxHours)
                return $"A {r.User.Role} can book at most {r.User.MaxHours} hour(s) at a time.";
            return base.Handle(r);
        }
    }

    // 5) ساعات العمل وفترة الصيانة
    public class HoursCheck : BookingHandler
    {
        public override string Handle(BookingRequest r)
        {
            var res = r.Resource;
            if (r.Start.Hour < res.OpenHour || r.End > r.Start.Date.AddHours(res.CloseHour))
                return $"'{res.Name}' is open only from {res.OpenHour}:00 to {res.CloseHour}:00.";
            if (res.IsUnderMaintenance(r.Start, r.End))
                return $"'{res.Name}' is under maintenance from {res.MaintenanceFrom:g} to {res.MaintenanceTo:g}.";
            return base.Handle(r);
        }
    }

    // 6) منع التعارض مع حجز آخر أو حدث مستورد من التقويم
    public class ConflictCheck : BookingHandler
    {
        public override string Handle(BookingRequest r)
        {
            var store = DataStore.Instance;   // Singleton
            // نفس المستخدم لا يحجز نفس المورد مرتين في نفس الوقت
            if (store.Reservations.Any(x => x != r.Ignore && x.User == r.User && x.Resource == r.Resource && x.State.IsActive && x.Overlaps(r.Start, r.End)))
                return $"You already have a booking for '{r.Resource.Name}' at this time.";
            // المورد يقبل حجوزات حتى تمتلئ سعته، بعدها يُرفض ويمكن الانضمام لقائمة الانتظار
            if (r.Resource.PlacesLeft(r.Start, r.End, r.Ignore) == 0)
                return $"'{r.Resource.Name}' is full at this time ({r.Resource.Capacity}/{r.Resource.Capacity} places booked). You can join the waitlist.";
            if (store.ExternalEvents.Any(e => e.ResourceName == r.Resource.Name && e.Start < r.End && e.End > r.Start))
                return $"'{r.Resource.Name}' has an imported calendar event at this time.";
            return base.Handle(r);
        }
    }
}
