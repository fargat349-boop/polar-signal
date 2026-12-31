
static HWND wallpaper(bool request){
 HWND pm=FindWindowW(L"Progman",nullptr);
 if(!pm)return nullptr;
 auto locate=[&]()->HWND{
  if(FindWindowExW(pm,nullptr,L"SHELLDLL_DefView",nullptr)){
    HWND r=FindWindowExW(pm,nullptr,L"WorkerW",nullptr);
    if(r)return r;
  }
  for(HWND h=GetTopWindow(nullptr);h;h=GetWindow(h,GW_HWNDNEXT)){
    if(FindWindowExW(h,nullptr,L"SHELLDLL_DefView",nullptr)){
      HWND n=FindWindowExW(nullptr,h,L"WorkerW",nullptr);
      if(n&&!FindWindowExW(n,nullptr,L"SHELLDLL_DefView",nullptr))return n;
    }
  }return nullptr;
 };
 auto found=locate();
 if(!found&&request){
  DWORD_PTR res{};for(auto p:{0,1})SendMessageTimeoutW(pm,0x052C,13,p,SMTO_ABORTIFHUNG,750,&res);
  found=locate();
 }
 return found;
}
static bool occupied(HWND parent){
 for(HWND w=FindWindowExW(parent,0,nullptr,nullptr);w;w=FindWindowExW(parent,w,nullptr,nullptr)){
  DWORD pid;GetWindowThreadProcessId(w,&pid);if(pid==GetCurrentProcessId())continue;
  RECT r{};GetWindowRect(w,&r);if(r.right-r.left>=970&&r.bottom-r.top>=800)return true;
 }return false;
}
int WINAPI WinMain(HINSTANCE hi,HINSTANCE,LPSTR args,int){
 SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
 wchar_t buf[4096]{};GetModuleFileNameW(nullptr,buf,4096);base=filesystem::path(buf).parent_path();
 bool test=string(args)=="--test";
 if(string(args)=="--inspect"){auto p=wallpaper(false);return !p?2:occupied(p)?3:0;}
 HANDLE owner=nullptr;
 if(!test){
  auto pid=strtoul(args,nullptr,10);if(!pid)return 11;owner=OpenProcess(SYNCHRONIZE,FALSE,pid);if(!owner)return 12;
 }
 auto id=test?L"Local\\PSDeskEngineTest":L"Local\\PSDeskEngineStop";
 HANDLE stop=CreateEvent(nullptr,TRUE,FALSE,id);if(!stop||GetLastError()==ERROR_ALREADY_EXISTS)return 1;
 WNDCLASS wc{};wc.hInstance=hi;wc.lpszClassName=L"PSDeskFilm";wc.lpfnWndProc=proc;if(!RegisterClass(&wc))return 5;
 wc.lpszClassName=L"PSDeskPoster";if(!RegisterClass(&wc))return 8;
 CoInitializeEx(nullptr,COINIT_MULTITHREADED);if(FAILED(MFStartup(MF_VERSION)))return 6;
 auto hr=CoCreateInstance(CLSID_MFMediaEngineClassFactory,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&factory));if(FAILED(hr))return 7;
 for(int i=0;i<3;i++){auto path=base/L"Media"/files[i];if(!filesystem::exists(path))return 9;std::wstring full=path.generic_wstring();names[i]=L"file:///"+full;}
 int rc=0;ULONGLONG start=GetTickCount64(),next=0,probe=0;int initialized=0;bool running=true;
 auto folder=filesystem::path(_wgetenv(L"LOCALAPPDATA"))/L"PolarSignal";
 ofstream out(test?filesystem::current_path()/L"video-test.txt":folder/L"engine.log",ios::app);
 HWND dummy=test?CreateWindowExW(WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW,L"STATIC",L"",WS_POPUP,-1080,-478,4720,1927,0,0,hi,0):nullptr;
 int phase=0;bool played[3]={},still[3]={};int loops=0;
 while(running){
 MSG m;while(PeekMessage(&m,0,0,0,PM_REMOVE)){TranslateMessage(&m);DispatchMessage(&m);}
 if(WaitForSingleObject(stop,0)==0||(!test&&WaitForSingleObject(owner,0)==0))break;
 auto now=GetTickCount64();
 if(now<next){MsgWaitForMultipleObjects(1,&stop,FALSE,90,QS_ALLINPUT);continue;}
 next=now+650;
 layer=test?dummy:wallpaper(now-probe>5000);if(!test&&now-probe>5000)probe=now;
 if(!layer||!IsWindow(layer)){if(test){rc=13;break;}continue;}
 if(!test&&occupied(layer)){out<<"occupied: desktop unchanged"<<endl;rc=14;break;}
 {Poster posters[3];View screens[3];ULONGLONG check=0;
 out<<"layer ready"<<endl;initialized++;
 for(;;){
 while(PeekMessage(&m,0,0,0,PM_REMOVE)){TranslateMessage(&m);DispatchMessage(&m);}
 if(WaitForSingleObject(stop,0)==0||(!test&&WaitForSingleObject(owner,0)==0)){running=false;break;}
 now=GetTickCount64();
 if(now>=check){
 check=now+185;
 if(!IsWindow(layer)||(!test&&layer!=wallpaper(false)))break;
 auto c=test?Coverage{}:Coverage::read();
 if(test){phase=int((now-start)/1000);c.game=phase==4||phase==5;}
 if(!test&&filesystem::exists(folder/L"paused.flag"))c.game=true;
 for(int i=0;i<3;i++){
  auto &s=screens[i];auto &p=posters[i];
  p.update(i,c.paused(i)||!s.w||!s.running||GetPropW(s.w,L"Error")||!GetPropW(s.w,L"Time"));
  s.update(i,!c.paused(i));
  if(test){
    if(phase<4&&s.w&&uintptr_t(GetPropW(s.w,L"Time"))>15&&uintptr_t(GetPropW(s.w,L"Frames"))>2&&!GetPropW(s.w,L"Error"))played[i]=true;
    if(phase==5&&p.shown&&!s.running)still[i]=true;
    if(phase>=9){out<<i<<" decoded="<<played[i]<<" poster="<<still[i]<<" resumed="<<(s.running&&s.w&&GetPropW(s.w,L"Time"))<<" frames="<<uintptr_t(GetPropW(s.w,L"Frames"))<<" error="<<uintptr_t(GetPropW(s.w,L"Error"))<<endl;
      if(!played[i]||!still[i]||!s.running||!s.w||!GetPropW(s.w,L"Time")||GetPropW(s.w,L"Error"))rc=15;}
  }
 }
 if(test&&phase>=9){running=false;break;}
 if(test&&phase>=6&&initialized==1){DestroyWindow(dummy);dummy=CreateWindowExW(WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW,L"STATIC",L"",WS_POPUP,-1080,-478,4720,1927,0,0,hi,0);break;}
 if(!test&&++loops%320==0)out<<"mask="<<c.mask<<" game="<<c.game<<endl;
 }
 MsgWaitForMultipleObjects(1,&stop,FALSE,90,QS_ALLINPUT);
 }}
 }
 if(dummy)DestroyWindow(dummy);
 factory->Release();MFShutdown();CoUninitialize();CloseHandle(stop);if(owner)CloseHandle(owner);return rc;
}