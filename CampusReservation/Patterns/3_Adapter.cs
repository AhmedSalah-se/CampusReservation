using System.Globalization;

namespace CampusReservation
{
    // ===================================================================
    // النمط 3: Adapter  (نمط هيكلي - Structural)
    // ===================================================================
    // المشكلة:
    //   تقويم الجامعة الخارجي (نظام قديم وهمي) يستخدم صيغة نصية مختلفة:
    //       yyyyMMdd;HHmm;minutes;title;resource
    //   مثال: 20261212;1400;90;Seminar;Lecture Hall H1
    //   أما برنامجنا فيستخدم كائنات CalendarEvent فيها Start و End.
    //   لا نستطيع تعديل النظام الخارجي.
    //
    // الحل:
    //   - ICalendarService      : الواجهة التي يفهمها برنامجنا (Target)
    //   - LegacyCampusCalendar  : النظام الخارجي القديم (Adaptee)
    //   - CalendarAdapter       : المحوّل؛ يطبق ICalendarService ويستخدم
    //                             النظام القديم من الداخل ويحوّل بين الصيغتين.
    // ===================================================================

    // الواجهة التي يتعامل معها برنامجنا
    public interface ICalendarService
    {
        List<CalendarEvent> Import(string externalText);
        string Export(IEnumerable<CalendarEvent> events);
    }

    // النظام الخارجي القديم (نعتبره مكتبة جاهزة لا نعدلها)
    public class LegacyCampusCalendar
    {
        // يقرأ النص ويرجع كل سطر كمصفوفة حقول مفصولة بـ ;
        public List<string[]> ReadRecords(string raw) =>
            raw.Split('\n')
               .Select(line => line.Trim())
               .Where(line => line.Length > 0 && !line.StartsWith("#"))   // # = تعليق
               .Select(line => line.Split(';'))
               .ToList();

        // يكتب سجلاً واحداً بصيغته
        public string WriteRecord(string date, string time, int minutes, string title, string resource) =>
            $"{date};{time};{minutes};{title};{resource}";
    }

    // المحوّل
    public class CalendarAdapter : ICalendarService
    {
        // المحوّل "يحتوي" على النظام القديم (Object Adapter)
        private readonly LegacyCampusCalendar _legacy = new LegacyCampusCalendar();

        public List<CalendarEvent> Import(string externalText)
        {
            var result = new List<CalendarEvent>();
            foreach (string[] f in _legacy.ReadRecords(externalText))
            {
                if (f.Length < 4)
                    throw new FormatException("Each line must be: yyyyMMdd;HHmm;minutes;title;resource");

                // تحويل صيغة النظام القديم إلى DateTime
                DateTime start = DateTime.ParseExact(f[0] + f[1], "yyyyMMddHHmm", CultureInfo.InvariantCulture);
                result.Add(new CalendarEvent
                {
                    Start = start,
                    End = start.AddMinutes(int.Parse(f[2])),
                    Title = f[3],
                    ResourceName = f.Length > 4 ? f[4].Trim() : ""
                });
            }
            return result;
        }

        public string Export(IEnumerable<CalendarEvent> events)
        {
            // تحويل كل حدث من شكلنا إلى سطر بصيغة النظام القديم
            var lines = events.Select(e => _legacy.WriteRecord(
                e.Start.ToString("yyyyMMdd"), e.Start.ToString("HHmm"),
                (int)(e.End - e.Start).TotalMinutes, e.Title, e.ResourceName));
            return "# yyyyMMdd;HHmm;minutes;title;resource" + Environment.NewLine + string.Join(Environment.NewLine, lines);
        }
    }
}
