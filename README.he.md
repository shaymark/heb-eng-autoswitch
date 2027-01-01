# מחליף שפה אוטומטי · AutoSwitch

AutoSwitch היא תוכנה חופשית בקוד פתוח ל־**macOS** ול־**Windows**. היא רצה ברקע ומתקנת אוטומטית טקסט שהוקלד בפריסת מקלדת שגויה בין **עברית (SI-1452)** ל־**אנגלית (US QWERTY)**.

אם התכוונתם לכתוב `שלום` והמקלדת נשארה על אנגלית, מתקבל `akuo`. אם התכוונתם לכתוב `hello` והמקלדת על עברית, מתקבל `יקךךם`. AutoSwitch מזהה את חוסר ההתאמה, מחליף את הג׳יבריש במילה שהתכוונתם אליה, ומעביר את שפת הקלט במערכת כדי שאפשר להמשיך להקליד.

**English:** [README.md](README.md)

## הורדה

גרסה אחרונה: [v0.1.4](https://github.com/shaymark/heb-eng-autoswitch/releases/tag/v0.1.4)

| מערכת | קובץ |
| --- | --- |
| macOS | [AutoSwitch-macOS.dmg](https://github.com/shaymark/heb-eng-autoswitch/releases/download/v0.1.4/AutoSwitch-macOS.dmg) או [AutoSwitch-macOS.app.zip](https://github.com/shaymark/heb-eng-autoswitch/releases/download/v0.1.4/AutoSwitch-macOS.app.zip) |
| Windows | [AutoSwitch-Windows.zip](https://github.com/shaymark/heb-eng-autoswitch/releases/download/v0.1.4/AutoSwitch-Windows.zip) |

הבילדים **אינם חתומים**. זה צפוי בגרסת הקוד הפתוח הראשונה.

## מה התוכנה עושה

- רצה ברקע: בשורת התפריטים ב־macOS ובמגש המערכת ב־Windows.
- עוקבת אחרי הקלדה באופן גלובלי.
- אחרי כמה תווים במילה (בערך 3–5, או בגבול מילה) בודקת אם המחרוזת היא ג׳יבריש בפריסה הנוכחית אבל מילה אמיתית בפריסה השנייה.
- מוחקת את התווים השגויים, מקלידה מחדש את הטקסט המומר, ומחליפה את שפת הקלט.
- מעבר באמצע משפט עובד לשני הכיוונים: עברית → אנגלית → עברית.
- קיצור ידני ממיר את המילה האחרונה או את הבחירה.
- **Backspace מיד אחרי** המרה אוטומטית או ידנית מבטל אותה.
- הגדרות: הפעלה/כיבוי, רגישות, קיצור, אפליקציות מוחרגות, הפעלה עם הכניסה למערכת.
- ממשק בעברית (ברירת מחדל) ובאנגלית, כולל תמיכה בכתיבה מימין לשמאל.

הזיהוי משתמש במילוני תדירות מקומיים לעברית ולאנגלית ובניקוד n-gram של תווים. הוא מתעלם משדות סיסמה כשמערכת ההפעלה חושפת אותם, ומדלג על כתובות, אימייל, מספרים, מחרוזות שנראות כמו קוד, ומילים קצרות דו־משמעיות. מסופים, סביבות פיתוח ומנהלי סיסמאות מוחרגים כברירת מחדל וניתנים לעריכה בהגדרות.

## פרטיות

**הכול נשאר על המחשב שלכם.**

- אין גישה לרשת
- אין טלמטריה
- אין שמירה של הקשות, אלא אם מפעילים במפורש את יומן הניפוי ב־Windows
- המילונים והזיהוי רצים מקומית

האפליקציות לא שולחות טקסט מוקלד לשום מקום.

### יומן ניפוי ב־Windows

היומן כבוי כברירת מחדל. כדי לתעד המרה שעדיין יוצאת שגויה:

1. פתחו הגדרות מתפריט המגש.
2. סמנו **יומן ניפוי מקומי (debug.log)** ושמרו.
3. שחזרו את הבעיה.
4. פתחו את `%LOCALAPPDATA%\AutoSwitch\debug.log` (למשל `C:\Users\<you>\AppData\Local\AutoSwitch\debug.log`).

כל שורת המרה רושמת את המקשים שנאגרו, את כיוון ההמרה, את הפלט המתוכנן, את רצף `SendInput` ואת ערך החזרה של `SendInput`. הקובץ נשאר על המחשב. כבו את הסימון כשסיימתם.

## התקנה ב־macOS

1. הורידו את `AutoSwitch-macOS.dmg` ופתחו אותו.
2. גררו את `AutoSwitch.app` לתיקיית Applications, או הפעילו מתוך קובץ ה־DMG.
3. הבילד אינו חתום. ב־Finder לחצו **קליק ימני על האפליקציה → Open**, ואשרו. אם macOS עדיין חוסם: **System Settings → Privacy & Security → Open Anyway**.
4. אשרו את ההרשאות כשיתבקשו:
   - **Accessibility**
   - **Input Monitoring**
5. AutoSwitch תופיע בשורת התפריטים. צריך שגם עברית וגם אנגלית יהיו מופעלות תחת **System Settings → Keyboard → Input Sources**. מומלץ **Hebrew – PC** אם רוצים את מיפוי הפיסוק של SI-1452.

## התקנה ב־Windows

1. הורידו את `AutoSwitch-Windows.zip` וחלצו אותו.
2. הפעילו את `AutoSwitch.exe`.
3. אם מופיע SmartScreen: **More info → Run anyway**.
4. AutoSwitch תופיע במגש המערכת. צריך להתקין גם עברית וגם English (United States).

## איך משתמשים

1. השאירו את AutoSwitch פועלת.
2. הקלידו כרגיל. אין צורך להחליף שפה ידנית.
3. אם ההמרה הייתה שגויה, לחצו מיד **Backspace** כדי לבטל.
4. להמרה ידנית:
   - ברירת מחדל ב־macOS: **⌘⇧L**
   - ברירת מחדל ב־Windows: **Ctrl+Shift+L**
5. פתחו הגדרות מתפריט שורת התפריטים / המגש כדי לשנות רגישות, קיצור, אפליקציות מוחרגות, שפה או הפעלה עם הכניסה.

## בנייה מהמקור

לוגיקת הזיהוי המשותפת נמצאת ב־`core/` (Rust) ומכוסה בבדיקות יחידה.

### בדיקות הליבה

```bash
cargo test --manifest-path core/Cargo.toml --release
```

### macOS

נדרשים כלי Xcode ו־Rust.

```bash
bash macos/build.sh
```

פלט: `dist/macos/AutoSwitch-macOS.dmg` ו־`dist/macos/AutoSwitch-macOS.app.zip`.

### Windows

נדרשים Rust, כלי MSVC ו־NET 8.

```powershell
./windows/build.ps1
```

פלט: `dist/windows/AutoSwitch-Windows.zip`.

## רישיון

הקוד ברישיון MIT. ראו [LICENSE](LICENSE). רישיונות נתוני המילונים מפורטים ב־[NOTICE](NOTICE).
