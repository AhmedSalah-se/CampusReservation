namespace CampusReservation
{
    // ===================================================================
    // النمط 5: State  (نمط سلوكي - Behavioral)
    // ===================================================================
    // المشكلة:
    //   الحجز يمر بدورة حياة، وكل عملية (موافقة، رفض، إلغاء، حضور، No-Show)
    //   مسموحة في حالات معينة فقط. كتابة ذلك بـ if/switch كثيرة يجعل الكود معقداً.
    //
    // الحل:
    //   كل حالة كلاس مستقل. الحجز (Reservation) يحتفظ بالحالة الحالية
    //   ويطلب منها تنفيذ العملية، والحالة تقرر: مسموح؟ وما الحالة التالية؟
    //
    // الانتقالات:
    //   Safety Review    --Approve--> Confirmed      (معامل)
    //   Pending Approval --Approve--> Confirmed      (قاعات)
    //   Safety Review / Pending Approval --Reject--> Rejected
    //   Safety Review / Pending Approval / Confirmed --Cancel--> Cancelled
    //   Confirmed --CheckIn--> Checked In
    //   Confirmed --NoShow--> No-Show
    // ===================================================================
    public interface IReservationState
    {
        string Name { get; }
        bool IsActive { get; }      // هل الحالة "تشغل" الموعد؟
        void Approve(Reservation r);
        void Reject(Reservation r);
        void Cancel(Reservation r);
        void CheckIn(Reservation r);
        void NoShow(Reservation r);
    }

    // كلاس أب: كل العمليات افتراضياً "غير مسموحة"، وكل حالة تسمح بما يخصها فقط
    public abstract class ReservationStateBase : IReservationState
    {
        public abstract string Name { get; }
        public virtual bool IsActive => false;

        protected void NotAllowed(string action) =>
            throw new InvalidOperationException($"Cannot {action} a reservation that is '{Name}'.");

        public virtual void Approve(Reservation r) => NotAllowed("approve");
        public virtual void Reject(Reservation r) => NotAllowed("reject");
        public virtual void Cancel(Reservation r) => NotAllowed("cancel");
        public virtual void CheckIn(Reservation r) => NotAllowed("check in");
        public virtual void NoShow(Reservation r) => NotAllowed("mark as no-show");
    }

    // مراجعة السلامة (للمعامل)
    public class SafetyReviewState : ReservationStateBase
    {
        public override string Name => "Safety Review";
        public override bool IsActive => true;
        public override void Approve(Reservation r) => r.SetState(new ConfirmedState());
        public override void Reject(Reservation r) => r.SetState(new RejectedState());
        public override void Cancel(Reservation r) => r.SetState(new CancelledState());
    }

    // بانتظار الموافقة (للقاعات)
    public class PendingApprovalState : ReservationStateBase
    {
        public override string Name => "Pending Approval";
        public override bool IsActive => true;
        public override void Approve(Reservation r) => r.SetState(new ConfirmedState());
        public override void Reject(Reservation r) => r.SetState(new RejectedState());
        public override void Cancel(Reservation r) => r.SetState(new CancelledState());
    }

    // مؤكد
    public class ConfirmedState : ReservationStateBase
    {
        public override string Name => "Confirmed";
        public override bool IsActive => true;
        public override void Cancel(Reservation r) => r.SetState(new CancelledState());

        // الحضور مسموح من قبل البداية بـ 15 دقيقة حتى نهاية الحجز
        public override void CheckIn(Reservation r)
        {
            if (DateTime.Now < r.Start.AddMinutes(-15) || DateTime.Now > r.End)
                throw new InvalidOperationException("Check-in is allowed only from 15 minutes before the start until the end.");
            r.SetState(new CheckedInState());
        }

        // لا يمكن اعتباره "لم يحضر" قبل أن يبدأ موعده
        public override void NoShow(Reservation r)
        {
            if (DateTime.Now < r.Start)
                throw new InvalidOperationException("Cannot mark no-show before the reservation starts.");
            r.SetState(new NoShowState());
        }
    }

    // تم الحضور
    public class CheckedInState : ReservationStateBase
    {
        public override string Name => "Checked In";
        public override bool IsActive => true;
    }

    // الحالات النهائية: لا تشغل الموعد ولا تسمح بأي عملية
    public class CancelledState : ReservationStateBase { public override string Name => "Cancelled"; }
    public class RejectedState : ReservationStateBase { public override string Name => "Rejected"; }
    public class NoShowState : ReservationStateBase { public override string Name => "No-Show"; }
}
