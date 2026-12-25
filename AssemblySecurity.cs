using System.Runtime.InteropServices;

// P/Invoke で読み込む DLL（user32 / shell32 / dwmapi）を System32 からだけ探す。
// アプリのフォルダーに置かれた同名の DLL を読み込んでしまう「DLL の植え付け」を防ぐ。
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
