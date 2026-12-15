using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;

namespace TaskbarStack
{
    // Interface text in Arabic and English. The choice is shared by every shortcut:
    // "auto" follows the Windows display language, "ar" and "en" force one.
    static class L
    {
        static readonly Dictionary<string, string[]> Strings = new Dictionary<string, string[]>
        {
            { "picker_title", new string[] { "إضافة تطبيق", "Add apps" } },
            { "picker_hint", new string[] { "اكتب للبحث، واضغط على التطبيقات اللي تبغى تضيفها", "Type to search, then click the apps you want to add" } },
            { "browse", new string[] { "تصفح ملف…", "Browse…" } },
            { "add", new string[] { "إضافة", "Add" } },
            { "cancel", new string[] { "إلغاء", "Cancel" } },
            { "loading_apps", new string[] { "جاري تحميل قائمة التطبيقات…", "Loading installed apps…" } },
            { "apps_failed", new string[] { "ما قدرت أقرأ قائمة التطبيقات. استخدم زر تصفح ملف.", "Could not read the list of apps. Use Browse instead." } },
            { "edit_hint", new string[] { "اسحب أي برنامج أو اختصار وأفلته هنا لإضافته، واسحب الأيقونات لإعادة ترتيبها.", "Drag any program or shortcut here to add it, and drag the icons to reorder them." } },
            { "done", new string[] { "تم", "Done" } },
            { "group_settings", new string[] { "إعدادات المجموعة", "Group settings" } },
            { "list_view", new string[] { "عرض القائمة", "List view" } },
            { "grid_view", new string[] { "عرض الشبكة", "Grid view" } },
            { "remove", new string[] { "إزالة", "Remove" } },
            { "menu_add", new string[] { "إضافة تطبيق…", "Add app…" } },
            { "menu_edit", new string[] { "تعديل المجموعة", "Edit group" } },
            { "menu_icon", new string[] { "تغيير أيقونة المجموعة…", "Change group icon…" } },
            { "menu_view_grid", new string[] { "العرض: شبكة", "View: grid" } },
            { "menu_view_list", new string[] { "العرض: قائمة", "View: list" } },
            { "size_small", new string[] { "صغير", "small" } },
            { "size_large", new string[] { "كبير", "large" } },
            { "size_medium", new string[] { "متوسط", "medium" } },
            { "icon_size", new string[] { "حجم الأيقونات: ", "Icon size: " } },
            { "menu_new", new string[] { "إنشاء مجموعة جديدة…", "Create a new group…" } },
            { "menu_about", new string[] { "حول التطبيق", "About" } },
            { "cant_open", new string[] { "ما قدرت أفتح ", "Could not open " } },
            { "not_pinned", new string[] { "ما لقيت التطبيق مثبّت في شريط المهام. ثبّته أولاً ثم غيّر الأيقونة.", "This shortcut is not pinned to the taskbar. Pin it first, then change its icon." } },
            { "icon_changed", new string[] { "تم تغيير الأيقونة. تظهر بعد إعادة تشغيل Windows Explorer.\n\nتبغى أعيد تشغيله الآن؟ (شريط المهام يختفي ثواني ويرجع)", "The icon was changed. It appears after Windows Explorer restarts.\n\nRestart it now? (The taskbar disappears for a few seconds.)" } },
            { "add_app", new string[] { "إضافة تطبيق", "Add app" } },
            { "developed_by", new string[] { "تطوير: ", "Developed by " } },
            { "welcome_title", new string[] { "مرحباً بك في Taskbar Stack", "Welcome to Taskbar Stack" } },
            { "welcome_text", new string[] { "اجمع تطبيقاتك في أيقونة واحدة على شريط المهام. اختر اسماً للاختصار، وسيتم إنشاؤه وإضافته لشريط المهام.", "Group your apps behind a single taskbar icon. Choose a name for the shortcut; it will be created and added to the taskbar." } },
            { "shortcut_name", new string[] { "اسم الاختصار", "Shortcut name" } },
            { "create_pin", new string[] { "إنشاء وإضافة لشريط المهام", "Create and add to taskbar" } },
            { "need_name", new string[] { "اكتب اسماً للاختصار.", "Enter a name for the shortcut." } },
            { "name_exists", new string[] { "يوجد اختصار بهذا الاسم. اختر اسماً آخر.", "A shortcut with this name already exists. Choose another name." } },
            { "creating", new string[] { "جاري إنشاء الاختصار وإضافته لشريط المهام…", "Creating the shortcut and adding it to the taskbar…" } },
            { "create_failed", new string[] { "تعذّر إنشاء الاختصار: ", "Could not create the shortcut: " } },
            { "auto_drag", new string[] { "جاري سحب الأيقونة إلى شريط المهام… لا تحرّك الماوس لثوانٍ.", "Dragging the icon to the taskbar… please don't move the mouse for a few seconds." } },
            { "drag_title", new string[] { "أضف الاختصار لشريط المهام", "Add the shortcut to the taskbar" } },
            { "drag_text", new string[] { "تم إنشاء \"{0}\". اسحب الأيقونة التالية وأفلتها على شريط المهام، وستكمل الواجهة تلقائياً.", "\"{0}\" was created. Drag the icon below and drop it on the taskbar; setup continues by itself." } },
            { "drag_manual", new string[] { "لم تنجح الإضافة التلقائية. اسحب الأيقونة بنفسك إلى شريط المهام.", "The automatic step did not work. Drag the icon to the taskbar yourself." } },
            { "skip_pin", new string[] { "متابعة بدون إضافة", "Continue without adding" } },
            { "about_title", new string[] { "حول التطبيق", "About" } },
            { "version", new string[] { "الإصدار ", "Version " } },
            { "about_text", new string[] { "أيقونة واحدة في شريط المهام تجمع التطبيقات التي تختارها.", "One taskbar icon that opens the apps you choose." } },
            { "close", new string[] { "إغلاق", "Close" } },
            { "language", new string[] { "اللغة: ", "Language: " } },
            { "lang_auto", new string[] { "تلقائي", "Automatic" } },
        };

        static string pref = "auto";
        static bool arabic;

        static string SettingsPath
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(Path.Combine(root, "TaskbarStack"), "settings.txt");
            }
        }

        public static string Pref { get { return pref; } }
        public static bool IsArabic { get { return arabic; } }
        public static FlowDirection Flow { get { return arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; } }

        public static void Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    foreach (string line in File.ReadAllLines(SettingsPath))
                    {
                        if (line == "lang=ar") pref = "ar";
                        else if (line == "lang=en") pref = "en";
                    }
                }
            }
            catch { }
            Apply();
        }

        public static void Set(string value)
        {
            pref = value == "ar" || value == "en" ? value : "auto";
            Apply();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                File.WriteAllText(SettingsPath, "lang=" + pref);
            }
            catch { }
        }

        static void Apply()
        {
            if (pref == "ar") arabic = true;
            else if (pref == "en") arabic = false;
            else arabic = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar";
        }

        // The name of the current choice, as shown in the settings menu.
        public static string PrefName
        {
            get
            {
                if (pref == "ar") return "العربية";
                if (pref == "en") return "English";
                return T("lang_auto");
            }
        }

        public static string T(string key)
        {
            string[] pair;
            if (!Strings.TryGetValue(key, out pair)) return key;
            return pair[arabic ? 0 : 1];
        }
    }
}
