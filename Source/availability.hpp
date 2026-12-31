#include <dwmapi.h>
struct Coverage {
 bool game=false;unsigned mask=0;
 static BOOL CALLBACK examine(HWND w,LPARAM p){
  if(!IsWindowVisible(w)||IsIconic(w)||GetWindowLongW(w,GWL_EXSTYLE)&WS_EX_TRANSPARENT)return TRUE;
  RECT r{};if(!GetWindowRect(w,&r)||r.right-r.left<970||r.bottom-r.top<800)return TRUE;
  wchar_t cl[128]{};GetClassNameW(w,cl,128);
  if(!wcscmp(cl,L"Progman")||!wcscmp(cl,L"WorkerW")||!wcscmp(cl,L"Windows.UI.Core.CoreWindow"))return TRUE;
  DWORD cloaked=0;if(SUCCEEDED(DwmGetWindowAttribute(w,DWMWA_CLOAKED,&cloaked,sizeof cloaked))&&cloaked)return TRUE;
  auto &s=*(Coverage*)p;
  DWORD pid{};GetWindowThreadProcessId(w,&pid);
  auto h=OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION,FALSE,pid);
  wchar_t path[1024]{};DWORD len=1024;
  if(h){QueryFullProcessImageNameW(h,0,path,&len);CloseHandle(h);}
  CharLowerBuffW(path,wcslen(path));std::wstring exe(path);

  if(exe.ends_with(L"\\steamwebhelper.exe")||exe.ends_with(L"\\steam.exe"))return TRUE;bool game=!wcscmp(cl,L"UnityWndClass")||!wcscmp(cl,L"UnrealWindow")||!wcsncmp(cl,L"SDL",3)||!wcsncmp(cl,L"GLFW",4)||!wcscmp(cl,L"Valve001")||exe.find(L"\\steamapps\\common\\")!=std::wstring::npos||exe.find(L"\\epic games\\")!=std::wstring::npos||exe.ends_with(L"\\rustclient.exe")||exe.ends_with(L"-shipping.exe");
  if(game)s.game=true;
  int i=0;
  for(POINT pt:{POINT{-500,500},POINT{1200,500},POINT{3000,500}}){
   MONITORINFO m{sizeof m};int bit=1<<i++;
   if(!GetMonitorInfoW(MonitorFromPoint(pt,MONITOR_DEFAULTTONULL),&m)){s.game=true;continue;}
   RECT a=m.rcWork,b=m.rcMonitor;
   if(r.left<=a.left+10&&r.right>=a.right-10&&r.top<=a.top+10&&r.bottom>=a.bottom-10){
    s.mask|=bit;
    if(r.left<=b.left&&r.top<=b.top&&r.bottom>=b.bottom&&r.right>=b.right&&!IsZoomed(w)&&wcsncmp(cl,L"Chrome_WidgetWin",16)&&wcscmp(cl,L"MozillaWindowClass")&&wcscmp(cl,L"CabinetWClass")&&!(GetWindowLongW(w,GWL_STYLE)&WS_CAPTION))s.game=true;
   }
  }
  return TRUE;
 }
 static Coverage read(){Coverage s;EnumWindows(examine,(LPARAM)&s);return s;}
 bool paused(int i)const{return game||(mask&(1<<i));}
};

