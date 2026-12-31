#include <d3d11.h>
#include <dcomp.h>
#include <wincodec.h>
#include <wrl/client.h>
#include <vector>
using Microsoft::WRL::ComPtr;
struct Poster {
 HWND win{};
 ComPtr<IDCompositionTarget> target;
 ComPtr<IDCompositionDevice> compositor;
 ComPtr<IDCompositionVisual> visual;
 ComPtr<IDCompositionSurface> surface;
 ~Poster(){if(win)DestroyWindow(win);}
 HRESULT create(int i){
 #define TRYNS(x) do{auto result=(x);if(FAILED(result))return result;}while(false)
 auto image=base/L"Media"/files[i];image.replace_extension(L".jpg");
 auto r=zones[i];POINT origin{r.left,r.top};ScreenToClient(layer,&origin);
 UINT width=r.right-r.left,height=r.bottom-r.top;
 ComPtr<IWICImagingFactory> factory;
 TRYNS(CoCreateInstance(CLSID_WICImagingFactory,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&factory)));
 ComPtr<IWICBitmapDecoder> decoder;
 TRYNS(factory->CreateDecoderFromFilename(image.c_str(),nullptr,GENERIC_READ,WICDecodeMetadataCacheOnLoad,&decoder));
 ComPtr<IWICBitmapFrameDecode> frame;TRYNS(decoder->GetFrame(0,&frame));
 UINT a,b;TRYNS(frame->GetSize(&a,&b));if(a!=width||b!=height)return E_INVALIDARG;
 ComPtr<IWICFormatConverter> convert;TRYNS(factory->CreateFormatConverter(&convert));
 TRYNS(convert->Initialize(frame.Get(),GUID_WICPixelFormat32bppBGRA,WICBitmapDitherTypeNone,nullptr,0,WICBitmapPaletteTypeCustom));
 std::vector<BYTE> pixels(width*height*4);
 TRYNS(convert->CopyPixels(nullptr,width*4,pixels.size(),pixels.data()));
 static ComPtr<ID3D11Device> device;static ComPtr<ID3D11DeviceContext> ctx;
 if(!device)TRYNS(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,nullptr,0,D3D11_SDK_VERSION,&device,nullptr,&ctx));
 ComPtr<IDXGIDevice> dx;TRYNS(device.As(&dx));
 TRYNS(DCompositionCreateDevice(dx.Get(),IID_PPV_ARGS(&compositor)));
 TRYNS(compositor->CreateSurface(width,height,DXGI_FORMAT_B8G8R8A8_UNORM,DXGI_ALPHA_MODE_IGNORE,&surface));
 ComPtr<IDXGISurface> img;POINT offset{};
 TRYNS(surface->BeginDraw(nullptr,IID_PPV_ARGS(&img),&offset));
 ComPtr<ID3D11Texture2D> texture;TRYNS(img.As(&texture));
 D3D11_BOX box{UINT(offset.x),UINT(offset.y),0,UINT(offset.x)+width,UINT(offset.y)+height,1};
 ctx->UpdateSubresource(texture.Get(),0,&box,pixels.data(),width*4,0);ctx->Flush();
 TRYNS(surface->EndDraw());
 TRYNS(compositor->CreateVisual(&visual));TRYNS(visual->SetContent(surface.Get()));
 win=CreateWindowExW(WS_EX_TRANSPARENT|WS_EX_NOREDIRECTIONBITMAP|WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW,L"PSDeskPoster",L"",WS_CHILD|WS_DISABLED,origin.x,origin.y,width,height,layer,0,GetModuleHandleW(nullptr),0);
 if(!win)return E_FAIL;
 TRYNS(compositor->CreateTargetForHwnd(win,TRUE,&target));TRYNS(target->SetRoot(visual.Get()));
 TRYNS(compositor->Commit());TRYNS(compositor->WaitForCommitCompletion());
 SetPropW(win,L"Frames",HANDLE(1));return S_OK;
 #undef TRYNS
 }
 bool ready=false,attempted=false,shown=false;
 void update(int i,bool on){
 if(on&&!attempted){attempted=true;HRESULT result=create(i);ready=SUCCEEDED(result);if(!ready)printf("poster error %lx\n",result);}
 if(!ready||on==shown)return;
 if(on)SetWindowPos(win,HWND_TOP,0,0,0,0,SWP_SHOWWINDOW|SWP_NOACTIVATE|SWP_NOMOVE|SWP_NOSIZE);
 else ShowWindow(win,SW_HIDE);
 shown=on;
 }
};


