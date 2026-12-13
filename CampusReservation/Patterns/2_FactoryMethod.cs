namespace CampusReservation
{
    // ===================================================================
    // النمط 2: Factory Method  (نمط إنشائي - Creational)
    // ===================================================================
    // المشكلة:
    //   كل نوع مورد له قواعد مختلفة:
    //     - غرف المذاكرة والملاعب: للطلاب، حجز فوري.
    //     - المعامل: للدكاترة فقط، تحتاج تدريب "Lab Safety" + مراجعة سلامة.
    //     - القاعات: للدكاترة والموظفين، تحتاج موافقة الأدمن.
    //     - الأجهزة: للدكاترة والموظفين، حجز فوري.
    //   لو كتبنا هذه القواعد في كل مكان ننشئ فيه مورداً سيتكرر الكود.
    //
    // الحل:
    //   كلاس مجرد ResourceCreator فيه "دالة المصنع" CreateResource().
    //   كل Creator فرعي ينشئ نوعاً واحداً بقواعده الافتراضية.
    //   الدالة Create() تضبط الخصائص المشتركة (اسم، مبنى، سعة، مالك).
    //
    // المشاركون:
    //   Creator         = ResourceCreator
    //   ConcreteCreator = StudyRoomCreator, SportsFieldCreator, LabCreator, HallCreator, EquipmentCreator
    //   Product         = Resource
    //   ConcreteProduct = StudyRoom, SportsField, Lab, Hall, Equipment
    //
    // أين يُستخدم؟ في DataStore (البيانات الأولية) وفي تبويب Catalog عند الإضافة.
    // ===================================================================
    public abstract class ResourceCreator
    {
        // دالة المصنع: كل كلاس فرعي يقرر أي كائن ينشئ
        protected abstract Resource CreateResource();

        // تستخدم دالة المصنع ثم تضبط الخصائص المشتركة
        public Resource Create(string name, string building, int capacity, string owner)
        {
            Resource r = CreateResource();
            r.Name = name;
            r.Building = building;
            r.Capacity = capacity;
            r.Owner = owner;
            return r;
        }

        // تختار الـ Creator المناسب للنوع المختار في الواجهة
        public static ResourceCreator For(ResourceType type) => type switch
        {
            ResourceType.StudyRoom => new StudyRoomCreator(),
            ResourceType.SportsField => new SportsFieldCreator(),
            ResourceType.Lab => new LabCreator(),
            ResourceType.Hall => new HallCreator(),
            _ => new EquipmentCreator()
        };
    }

    // غرفة مذاكرة في المكتبة: للطلاب، حجز فوري
    public class StudyRoomCreator : ResourceCreator
    {
        protected override Resource CreateResource() => new StudyRoom
        {
            Features = { "Whiteboard" },
            OpenHour = 8, CloseHour = 22,
            AllowedRoles = { Role.Student }
        };
    }

    // ملعب: للطلاب، حجز فوري
    public class SportsFieldCreator : ResourceCreator
    {
        protected override Resource CreateResource() => new SportsField
        {
            Features = { "Lights" },
            OpenHour = 7, CloseHour = 23,
            AllowedRoles = { Role.Student }
        };
    }

    // معمل: للدكاترة فقط، تدريب سلامة + مراجعة سلامة
    public class LabCreator : ResourceCreator
    {
        protected override Resource CreateResource() => new Lab
        {
            Features = { "PCs", "Safety Kit" },
            OpenHour = 9, CloseHour = 17,
            AllowedRoles = { Role.Faculty },
            RequiredTraining = "Lab Safety",
            RequiresSafetyReview = true
        };
    }

    // قاعة: للدكاترة والموظفين، تحتاج موافقة الأدمن
    public class HallCreator : ResourceCreator
    {
        protected override Resource CreateResource() => new Hall
        {
            Features = { "Projector", "Microphone" },
            OpenHour = 8, CloseHour = 18,
            AllowedRoles = { Role.Faculty, Role.Staff },
            RequiresApproval = true
        };
    }

    // جهاز / أداة: للدكاترة والموظفين، حجز فوري
    public class EquipmentCreator : ResourceCreator
    {
        protected override Resource CreateResource() => new Equipment
        {
            OpenHour = 8, CloseHour = 20,
            AllowedRoles = { Role.Faculty, Role.Staff }
        };
    }
}
