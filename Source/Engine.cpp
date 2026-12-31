#define UNICODE
#define _UNICODE
#include <windows.h>
#include <algorithm>
#include <cstdio>
#include <string>
using namespace std;
HWND layer=nullptr;
#include <fstream>
#include <filesystem>
#include <atomic>
#include <tlhelp32.h>
#include "availability.hpp"
#include <mfapi.h>
#include <mfidl.h>
#include <initguid.h>
#include <mfmediaengine.h>
filesystem::path base;
const wchar_t *files[]={L"01-Robot.mp4",L"02-Fjord.mp4",L"03-Coupe.mp4"};
wstring names[3];
RECT zones[]={{-1080,-471,0,1449},{0,0,2560,1440},{2560,-478,3640,1442}};
#include "poster.hpp"
struct Notify:IMFMediaEngineNotify{
 LONG refs=1;atomic<DWORD> error{0};
 HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void**out)override{
  *out=nullptr;if(id!=IID_IUnknown&&id!=__uuidof(IMFMediaEngineNotify))return E_NOINTERFACE;
  *out=this;AddRef();return S_OK;}
 ULONG STDMETHODCALLTYPE AddRef()override{return InterlockedIncrement(&refs);}
 ULONG STDMETHODCALLTYPE Release()override{auto n=InterlockedDecrement(&refs);if(!n)delete this;return n;}
 HRESULT STDMETHODCALLTYPE EventNotify(DWORD event,DWORD_PTR a,DWORD b)override{
 if(event==MF_MEDIA_ENGINE_EVENT_NOTIFYSTABLESTATE)SetEvent((HANDLE)a);
 if(event==MF_MEDIA_ENGINE_EVENT_ERROR)error=b?b:a;
 return S_OK;}
};
IMFMediaEngineClassFactory* factory=nullptr;
struct View{
 HWND w=nullptr;Notify *notify=nullptr;IMFMediaEngineEx* engine=nullptr;bool running=false,synced=false;RECT dest{};
 ULONGLONG idle=0;
 void close(){
 if(engine){engine->Shutdown();engine->Release();engine=nullptr;}
 if(notify){notify->Release();notify=nullptr;}
 if(w)DestroyWindow(w);w=nullptr;running=false;}
 ~View(){close();}
 HRESULT open(int i){
 auto r=zones[i];POINT p{r.left,r.top};ScreenToClient(layer,&p);dest={0,0,r.right-r.left,r.bottom-r.top};
 w=CreateWindowExW(WS_EX_TRANSPARENT|WS_EX_NOREDIRECTIONBITMAP|WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW,L"PSDeskFilm",L"",WS_CHILD|WS_DISABLED,p.x,p.y,dest.right,dest.bottom,layer,0,GetModuleHandleW(nullptr),0);
 if(!w)return E_FAIL;
 IMFAttributes *attrs=nullptr;auto hr=MFCreateAttributes(&attrs,4);if(FAILED(hr))return hr;
 notify=new Notify;
 hr=attrs->SetUnknown(MF_MEDIA_ENGINE_CALLBACK,notify);
 if(SUCCEEDED(hr))hr=attrs->SetUINT64(MF_MEDIA_ENGINE_PLAYBACK_HWND,(UINT64)w);
 IMFMediaEngine *m=nullptr;
 if(SUCCEEDED(hr))hr=factory->CreateInstance(0,attrs,&m);attrs->Release();
 if(FAILED(hr))return hr;
 hr=m->QueryInterface(IID_PPV_ARGS(&engine));m->Release();if(FAILED(hr))return hr;
 engine->SetMuted(TRUE);engine->SetLoop(TRUE);
 auto url=SysAllocString(names[i].c_str());hr=engine->SetSource(url);SysFreeString(url);return hr;
 }
 void update(int i,bool on){
 if(!on){
 if(running){ShowWindow(w,SW_HIDE);engine->Pause();synced=false;running=false;idle=GetTickCount64();}
 if(w&&GetTickCount64()-idle>4000)close();return;}
 if(!w){HRESULT hr=open(i);if(FAILED(hr)){printf("open %lx\n",hr);close();return;}}
 if(!running){engine->Play();running=true;}
 if(notify->error){SetProp(w,L"Error",HANDLE(uintptr_t(notify->error.load())));ShowWindow(w,SW_HIDE);return;}
 double t=engine->GetCurrentTime(); if(t>.02 && !synced){engine->SetCurrentTime((GetTickCount64()%11000)/1000.0);synced=true;}
 SetProp(w,L"Time",HANDLE(uintptr_t(t*1000)));
 PROPVARIANT stat{};if(SUCCEEDED(engine->GetStatistics(MF_MEDIA_ENGINE_STATISTIC_FRAMES_RENDERED,&stat)))SetProp(w,L"Frames",HANDLE(uintptr_t(stat.ulVal)));PropVariantClear(&stat);
 if(t>.01&&!(GetWindowLongW(w,GWL_STYLE)&WS_VISIBLE)){
 auto hr=engine->UpdateVideoStream(nullptr,&dest,nullptr);if(FAILED(hr))SetProp(w,L"Error",HANDLE(uintptr_t(hr)));
 SetWindowPos(w,HWND_TOP,0,0,0,0,SWP_SHOWWINDOW|SWP_NOACTIVATE|SWP_NOMOVE|SWP_NOSIZE);
 }
 }
};
LRESULT CALLBACK proc(HWND w,UINT m,WPARAM a,LPARAM b){
 if(m==WM_NCHITTEST)return HTTRANSPARENT;if(m==WM_MOUSEACTIVATE)return MA_NOACTIVATE;
 return DefWindowProc(w,m,a,b);}
#include "loop.inc"