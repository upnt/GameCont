using System.Runtime.InteropServices;

// P/Invoke で読み込む DLLを System32 からだけ探す。
// アプリのフォルダーに置かれた同名の DLL を読み込んでしまう「DLL の植え付け」を防ぐ。
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
