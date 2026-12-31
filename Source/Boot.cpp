#define UNICODE
#include <windows.h>
#include <string>
#include <filesystem>
using namespace std;
int WINAPI WinMain(HINSTANCE,HINSTANCE,LPSTR raw,int){
 string a=raw;
 if(a!=""&&a!="--test"&&a!="--online-test"&&a!="--login"&&a!="--activate")return 11;
 wchar_t path[4096]{};GetModuleFileNameW(0,path,4096);auto base=filesystem::path(path).parent_path();
 wstring host=wstring(_wgetenv(L"ProgramFiles"))+L"\\dotnet\\dotnet.exe";
 wstring cmd=L"\""+host+L"\" \""+(base/L"Signal.dll").wstring()+L"\" "+wstring(a.begin(),a.end());
 STARTUPINFOW si{sizeof(si)};PROCESS_INFORMATION pi{};
 if(!CreateProcessW(host.c_str(),cmd.data(),nullptr,nullptr,FALSE,CREATE_NO_WINDOW,nullptr,nullptr,&si,&pi))return 12;
 CloseHandle(pi.hThread);WaitForSingleObject(pi.hProcess,INFINITE);DWORD code=0;GetExitCodeProcess(pi.hProcess,&code);CloseHandle(pi.hProcess);return (int)code;
}