// EVEING, MIU noncommercial source license 1.0. D3D11 FL11, one context per preview.
#include <d3d11.h>
#include <d3d9.h>
#include <dcomp.h>
#include "Appearance.h"
#include <dxgi1_4.h>
#include <wrl/client.h>
#include <new>
#include <map>
#include "miu_vs.h"
#include "miu_ps.h"
#include "resolve.h"
using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)
#define CHECK(expr) if (FAILED(expr)) return false
API long long MiuAdapter(wchar_t* name,UINT length){
    ComPtr<IDXGIFactory1> factory;
    ComPtr<IDXGIAdapter1> adapter;
    DXGI_ADAPTER_DESC1 desc={};
    if(!name||length<128||FAILED(CreateDXGIFactory1(IID_PPV_ARGS(&factory)))||
       FAILED(factory->EnumAdapters1(0,&adapter))||FAILED(adapter->GetDesc1(&desc)))return -1;
    wcsncpy_s(name,length,desc.Description,_TRUNCATE);
    return (long long)(desc.DedicatedVideoMemory/1048576);
}
struct Optics : Appearance {
    ComPtr<ID3D11Device> device;
    ComPtr<ID3D11DeviceContext> ctx;
    ComPtr<IDXGIAdapter3> adapter;
    ComPtr<ID3D11VertexShader> vs;
    ComPtr<ID3D11PixelShader> ps;
    ComPtr<ID3D11PixelShader> resolve;
    ComPtr<ID3D11ShaderResourceView> lighting[8][2];
    ComPtr<ID3D11Texture2D> surface, read;
    ComPtr<ID3D11RenderTargetView> target;
    ComPtr<IDXGISwapChain1> chain;
    UINT width=0, height=0;
    ComPtr<IDirect3D9Ex> interop;
    ComPtr<IDirect3DDevice9Ex> device9;
    ComPtr<IDirect3DSurface9> back;
    ComPtr<ID3D11RenderTargetView> shared;
    bool bridge(UINT w,UINT h){
        if(!device9){
            CHECK(Direct3DCreate9Ex(D3D_SDK_VERSION,&interop));
            D3DPRESENT_PARAMETERS d={};
            d.Windowed=TRUE; d.SwapEffect=D3DSWAPEFFECT_DISCARD;
            d.hDeviceWindow=GetDesktopWindow();d.BackBufferWidth=d.BackBufferHeight=1;
            CHECK(interop->CreateDeviceEx(0,D3DDEVTYPE_HAL,d.hDeviceWindow,
                D3DCREATE_HARDWARE_VERTEXPROCESSING|D3DCREATE_MULTITHREADED|D3DCREATE_FPU_PRESERVE,
                &d,nullptr,&device9));
        }
        HANDLE handle=nullptr;
        ComPtr<IDirect3DTexture9> bridgeTarget;
        ComPtr<ID3D11Texture2D> opened;
        CHECK(device9->CreateTexture(w,h,1,D3DUSAGE_RENDERTARGET,D3DFMT_A8R8G8B8,D3DPOOL_DEFAULT,&bridgeTarget,&handle));
        CHECK(device->OpenSharedResource(handle,IID_PPV_ARGS(&opened)));
        CHECK(device->CreateRenderTargetView(opened.Get(),nullptr,shared.ReleaseAndGetAddressOf()));
        CHECK(bridgeTarget->GetSurfaceLevel(0,back.ReleaseAndGetAddressOf()));
        return true;
    }
    // The compositor owns the transparent visual on the same HWND as the WPF pet.
    // Desktop frames are presented without loading the pixels into system memory.
    ComPtr<IDCompositionDevice> compositor;
    ComPtr<IDCompositionTarget> window;
    ComPtr<IDCompositionVisual> visual;
    ComPtr<IDXGIFactory2> factory;
    ComPtr<IDXGISwapChain1> desktop;
    ComPtr<ID3D11Texture2D> texture;
    ComPtr<ID3D11RenderTargetView> desktopTarget;
    UINT sharedWidth=0, windowWidth=0, windowHeight=0, busyFrames=0;
    // Reuse a completed desktop frame for the WPF portraits. Never stall on GPU readback.
    ComPtr<ID3D11Texture2D> portrait;
    bool capture=false,queued=false;
    HANDLE frameReady=nullptr;
    void releaseChain(){
        if(frameReady){CloseHandle(frameReady);frameReady=nullptr;}
        portrait.Reset();capture=queued=false;
        desktopTarget.Reset();texture.Reset();desktop.Reset();
    }
    void detach(){
        if(window){
            window->SetRoot(nullptr);
            compositor->Commit();
        }
        window.Reset();visual.Reset();compositor.Reset();factory.Reset();
        ctx->OMSetRenderTargets(0,nullptr,nullptr);
        releaseChain();sharedWidth=0;
    }
    ~Optics(){if(compositor)detach();}
    HRESULT attach(HWND hwnd){
        ComPtr<IDXGIDevice1> dxgi;
        ComPtr<IDXGIAdapter> monitor;
        if(FAILED(device.As(&dxgi))||FAILED(dxgi->GetAdapter(&monitor))||
           FAILED(monitor->GetParent(IID_PPV_ARGS(&factory))))return E_FAIL;
        dxgi->SetMaximumFrameLatency(1);
        if(FAILED(DCompositionCreateDevice(dxgi.Get(),IID_PPV_ARGS(&compositor)))||
           FAILED(compositor->CreateTargetForHwnd(hwnd,TRUE,&window))||
           FAILED(compositor->CreateVisual(&visual))||
           FAILED(window->SetRoot(visual.Get())))return E_FAIL;
        return S_OK;
    }
    HRESULT share(HWND hwnd,UINT size,UINT w,UINT h){
        if(!compositor && FAILED(attach(hwnd)))return E_FAIL;
        if(size!=sharedWidth){
            ctx->OMSetRenderTargets(0,nullptr,nullptr);
            releaseChain();
            DXGI_SWAP_CHAIN_DESC1 desc={};
            desc.Width=desc.Height=size;
            desc.Format=DXGI_FORMAT_B8G8R8A8_UNORM;
            desc.SampleDesc.Count=1;
            desc.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT;
            desc.BufferCount=3;
            desc.SwapEffect=DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
            desc.AlphaMode=DXGI_ALPHA_MODE_PREMULTIPLIED;
            desc.Flags=DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT;
            if(FAILED(factory->CreateSwapChainForComposition(device.Get(),&desc,nullptr,&desktop))){
                desc.Flags=0;
                if(FAILED(factory->CreateSwapChainForComposition(device.Get(),&desc,nullptr,&desktop)))return E_FAIL;
            }else{
                ComPtr<IDXGISwapChain2> paced;
                if(SUCCEEDED(desktop.As(&paced))&&SUCCEEDED(paced->SetMaximumFrameLatency(2)))
                    frameReady=paced->GetFrameLatencyWaitableObject();
            }
            if(FAILED(desktop->GetBuffer(0,IID_PPV_ARGS(&texture)))||
               FAILED(device->CreateRenderTargetView(texture.Get(),nullptr,&desktopTarget))||
               FAILED(visual->SetContent(desktop.Get())))return E_FAIL;
            D3D11_VIEWPORT vp={0,0,(float)size,(float)size,0,1};
            ctx->RSSetViewports(1,&vp);
        }
        UINT side=min(w,h);
        float f=(float)side/size;
        D2D_MATRIX_3X2_F matrix={f,0,0,f,(float)((w-side)/2),(float)((h-side)/2)};
        if(FAILED(visual->SetTransform(matrix))||FAILED(compositor->Commit()))return E_FAIL;
        sharedWidth=size;windowWidth=w;windowHeight=h;
        return S_OK;
    }

    UINT tw=0,th=0;bool valid=false;
    ComPtr<ID3D11Texture2D> now,previous;
    ComPtr<ID3D11RenderTargetView> current;
    ComPtr<ID3D11ShaderResourceView> history,fresh;
    bool temporal(UINT w,UINT h){
        if(tw==w&&th==h)return true;
        tw=th=0;valid=false;
        D3D11_TEXTURE2D_DESC d={w,h,1,1,DXGI_FORMAT_B8G8R8A8_UNORM,{1,0},D3D11_USAGE_DEFAULT,D3D11_BIND_SHADER_RESOURCE|D3D11_BIND_RENDER_TARGET};
        CHECK(device->CreateTexture2D(&d,nullptr,now.ReleaseAndGetAddressOf()));
        CHECK(device->CreateRenderTargetView(now.Get(),nullptr,current.ReleaseAndGetAddressOf()));
        CHECK(device->CreateShaderResourceView(now.Get(),nullptr,fresh.ReleaseAndGetAddressOf()));
        d.BindFlags=D3D11_BIND_SHADER_RESOURCE;
        CHECK(device->CreateTexture2D(&d,nullptr,previous.ReleaseAndGetAddressOf()));
        CHECK(device->CreateShaderResourceView(previous.Get(),nullptr,history.ReleaseAndGetAddressOf()));
        tw=w;th=h;return true;
    }
    bool render(UINT w,UINT h,const float* data,ID3D11RenderTargetView* dest,Miu::Cloth* actor=nullptr){
        if(!data||!dest)return false;
        bool taa=!actor&&data[87]>0;
        if(taa&&!temporal(w,h))return false;
        if(!outfit.render(device.Get(),ctx.Get(),params.Get(),data,actor?*actor:outfit.main))return false;
        D3D11_VIEWPORT vp={0,0,(float)w,(float)h,0,1};
        ctx->RSSetViewports(1,&vp);
        ctx->OMSetRenderTargets(1,taa?current.GetAddressOf():&dest,nullptr);
        ctx->Draw(3,0);
        ctx->OMSetRenderTargets(0,nullptr,nullptr);
        if(taa){
            ComPtr<ID3D11Resource> output;
            dest->GetResource(&output);
            if(valid&&data[79]>.5f){
                ID3D11ShaderResourceView* views[]={fresh.Get(),history.Get()};
                ctx->PSSetShaderResources(4,2,views);
                ctx->PSSetShader(resolve.Get(),nullptr,0);
                ctx->OMSetRenderTargets(1,&dest,nullptr);
                ctx->Draw(3,0);
                ctx->OMSetRenderTargets(0,nullptr,nullptr);
                ID3D11ShaderResourceView* none[]={nullptr,nullptr};
                ctx->PSSetShaderResources(4,2,none);
                ctx->PSSetShader(ps.Get(),nullptr,0);
            }else ctx->CopyResource(output.Get(),now.Get());
            ctx->CopyResource(previous.Get(),output.Get());
            valid=true;
        }else if(w>1)valid=false;
        return true;
    }
    bool init(HWND hwnd) {
        D3D_FEATURE_LEVEL level=D3D_FEATURE_LEVEL_11_0;
        CHECK(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            &level,1,D3D11_SDK_VERSION,&device,nullptr,&ctx));
        CHECK(device->CreateVertexShader(petVS,sizeof(petVS),nullptr,&vs));
        CHECK(device->CreatePixelShader(petPS,sizeof(petPS),nullptr,&ps));
        CHECK(device->CreatePixelShader(resolvePS,sizeof(resolvePS),nullptr,&resolve));
        if(!Appearance::init(device.Get(),ctx.Get()))return false;
        ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        ctx->VSSetShader(vs.Get(),nullptr,0);
        ctx->PSSetShader(ps.Get(),nullptr,0);
        ComPtr<IDXGIDevice1> dxgi;
        ComPtr<IDXGIAdapter> gpu;
        CHECK(device.As(&dxgi));
        CHECK(dxgi->GetAdapter(&gpu));
        gpu.As(&adapter);
        if (hwnd) {
            
            CHECK(gpu->GetParent(IID_PPV_ARGS(&factory)));
            DXGI_SWAP_CHAIN_DESC1 d={};
            d.Format=DXGI_FORMAT_B8G8R8A8_UNORM; d.SampleDesc.Count=1;
            d.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT; d.BufferCount=3;
            d.SwapEffect=DXGI_SWAP_EFFECT_FLIP_DISCARD;
            dxgi->SetMaximumFrameLatency(1);
            CHECK(factory->CreateSwapChainForHwnd(device.Get(),hwnd,&d,nullptr,nullptr,&chain));
            factory->MakeWindowAssociation(hwnd,DXGI_MWA_NO_ALT_ENTER);
        }
        return true;
    }
    bool resize(UINT w,UINT h) {
        width=height=0;
        ctx->OMSetRenderTargets(0,nullptr,nullptr);
        surface.Reset();target.Reset();read.Reset();
        if(chain) {
            CHECK(chain->ResizeBuffers(0,w,h,DXGI_FORMAT_UNKNOWN,0));
            CHECK(chain->GetBuffer(0,IID_PPV_ARGS(&surface)));
        } else {
            D3D11_TEXTURE2D_DESC d={w,h,1,1,DXGI_FORMAT_B8G8R8A8_UNORM,{1,0},D3D11_USAGE_DEFAULT,D3D11_BIND_RENDER_TARGET};
            CHECK(device->CreateTexture2D(&d,nullptr,&surface));
            d.Usage=D3D11_USAGE_STAGING;d.BindFlags=0;d.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
            CHECK(device->CreateTexture2D(&d,nullptr,&read));
        }
        CHECK(device->CreateRenderTargetView(surface.Get(),nullptr,&target));
        width=w;height=h;
        return true;
    }
};
API IDirect3DSurface9* WpfBridge(Optics* p,UINT w,UINT h){
    if(!w || !h){p->shared.Reset();p->back.Reset();return nullptr;}
    return p->bridge(w,h)?p->back.Get():nullptr;
}
API Optics* OpenOptics(HWND window) {
    auto p=new(std::nothrow) Optics;
    if(p && !p->init(window)){delete p; return nullptr;}
    return p;
}
// A shared device can serve any number of visible chat controls. Each owns only its output.
struct LiveSurface {
    std::map<UINT,Miu::Cloth> actors;
    ComPtr<IDirect3DSurface9> surface;
    ComPtr<ID3D11RenderTargetView> target;
    UINT size=0;
};
API LiveSurface* CreateLive(Optics* p,UINT size,IDirect3DSurface9** back){
    if(!p||!back||size<16||size>4096||!p->bridge(size,size))return nullptr;
    auto slot=new(std::nothrow) LiveSurface;
    if(!slot)return nullptr;
    slot->surface.Swap(p->back);slot->target.Swap(p->shared);slot->size=size;
    *back=slot->surface.Get();return slot;
}
API int DrawLive(Optics* p,LiveSurface* slot,const float* data){
    if(!p||!slot||!data||!p->render(slot->size,slot->size,data,slot->target.Get(),&slot->actors[0]))return -1;
    p->ctx->Flush();
    return SUCCEEDED(p->device->GetDeviceRemovedReason())?1:-1;
}
API int DrawTile(Optics* p,LiveSurface* slot,UINT size,UINT index,const float* data){
    if(!p||!slot||!data||!size)return -1;
    UINT cols=slot->size/size;
    if(index>=cols*cols)return -1;
    if((size!=p->width||size!=p->height)&&!p->resize(size,size))return -1;
    if(!p->render(size,size,data,p->target.Get(),&slot->actors[index]))return -1;
    ComPtr<ID3D11Resource> output;
    slot->target->GetResource(&output);
    p->ctx->CopySubresourceRegion(output.Get(),0,(index%cols)*size,(index/cols)*size,0,p->surface.Get(),0,nullptr);
    return 1;
}
API int SubmitLive(Optics* p){
    if(!p)return -1;
    p->ctx->Flush();
    return SUCCEEDED(p->device->GetDeviceRemovedReason())?1:-1;
}
API void ReleaseLive(LiveSurface* slot){delete slot;}
API double LocalPressure(Optics* p){
    DXGI_QUERY_VIDEO_MEMORY_INFO m={};
    return p&&p->adapter&&SUCCEEDED(p->adapter->QueryVideoMemoryInfo(0,DXGI_MEMORY_SEGMENT_GROUP_LOCAL,&m))&&m.Budget>0
        ? (double)m.CurrentUsage/(double)m.Budget : -1;
}
// Historical stickers share a device. Rebind their immutable lighting without a disk read or upload.
API int OpticsMapSlot(Optics* r,UINT index,int save){
    if(!r||index>=8)return 0;
    auto& pair=r->lighting[index];
    if(save){
        ID3D11ShaderResourceView* current[2]={};
        r->ctx->PSGetShaderResources(2,2,current);
        pair[0].Attach(current[0]);pair[1].Attach(current[1]);
    }else{
        if(!pair[0]||!pair[1])return 0;
        ID3D11ShaderResourceView* views[]={pair[0].Get(),pair[1].Get()};
        r->ctx->PSSetShaderResources(2,2,views);
        r->ctx->CSSetShaderResources(2,2,views);
        r->valid=false;
    }
    return 1;
}
API int OpticsLighting(Optics* r,const BYTE* bytes,UINT length){
    if(!r)return 0;
    r->valid=false;
    return r->setMap(r->device.Get(),r->ctx.Get(),bytes,length);
}
API int PaintMiu90(Optics* r,HWND hwnd,UINT size,UINT w,UINT h,const float* data){
    if(!r||!hwnd||!data||size<32||size>8192||!w||!h)return -1;
    if((size!=r->sharedWidth||w!=r->windowWidth||h!=r->windowHeight)&&FAILED(r->share(hwnd,size,w,h))){
        r->detach();return -1;
    }
    // When the compositor is busy, skip the whole pass before drawing the next pose.
    if(r->frameReady&&WaitForSingleObject(r->frameReady,0)==WAIT_TIMEOUT){
        if(++r->busyFrames<180||SUCCEEDED(r->device->GetDeviceRemovedReason()))return 0;
        r->detach();return -1;
    }
    if(!r->render(size,size,data,r->desktopTarget.Get()))return -1;
    if(r->capture&&r->portrait){
        r->ctx->CopyResource(r->portrait.Get(),r->texture.Get());
        r->queued=true;r->capture=false;
    }
    HRESULT hr=r->desktop->Present(0,DXGI_PRESENT_DO_NOT_WAIT);
    if(hr==DXGI_ERROR_WAS_STILL_DRAWING&&++r->busyFrames<180)return 0;
    r->busyFrames=0;
    if(FAILED(hr)){r->detach();return -1;}
    return 1;
}
API int MirrorMiu92(Optics* p,UINT size,BYTE* pixels,UINT stride){
    if(!p||!p->texture||!pixels||size!=p->sharedWidth||size<32||size>1024||stride<size*4)return -1;
    if(!p->portrait){
        D3D11_TEXTURE2D_DESC d={};
        p->texture->GetDesc(&d);
        if(d.Width!=size||d.Height!=size)return -1;
        d.Usage=D3D11_USAGE_STAGING;d.BindFlags=0;d.MiscFlags=0;d.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
        if(FAILED(p->device->CreateTexture2D(&d,nullptr,p->portrait.GetAddressOf())))return -1;
    }
    if(!p->queued){p->capture=true;return 0;}
    D3D11_MAPPED_SUBRESOURCE m={};
    HRESULT hr=p->ctx->Map(p->portrait.Get(),0,D3D11_MAP_READ,D3D11_MAP_FLAG_DO_NOT_WAIT,&m);
    if(hr==DXGI_ERROR_WAS_STILL_DRAWING)return 0;
    if(FAILED(hr))return -1;
    for(UINT y=0;y<size;y++)memcpy(pixels+y*stride,(BYTE*)m.pData+y*m.RowPitch,size*4);
    p->ctx->Unmap(p->portrait.Get(),0);
    p->queued=false;p->capture=true;
    return 1;
}
API void CloseOptics(Optics* p){delete p;}
API double LocalMB(Optics* p) {
    DXGI_QUERY_VIDEO_MEMORY_INFO m={};
    return p->adapter && SUCCEEDED(p->adapter->QueryVideoMemoryInfo(0,DXGI_MEMORY_SEGMENT_GROUP_LOCAL,&m))
        ? m.CurrentUsage/1048576.0 : -1;
}
API int DrawOptics(Optics* p,UINT w,UINT h,const float* data,BYTE* pixels,UINT stride) {
    if(!p || !w || !h || w>16384 || h>16384 || (pixels && stride<w*4))return -1;
    bool wpf=!p->chain && !pixels;
    if(wpf && !p->shared)return -1;
    if(!wpf && (w!=p->width || h!=p->height) && !p->resize(w,h))return -1;
    auto ctx=p->ctx.Get();
    if(!p->render(w,h,data,wpf?p->shared.Get():p->target.Get()))return -1;
    if(wpf){ctx->OMSetRenderTargets(0,nullptr,nullptr);ctx->Flush();return SUCCEEDED(p->device->GetDeviceRemovedReason())?1:-1;}
    if(p->chain && !pixels){
        HRESULT hr=p->chain->Present(1,0);
        return FAILED(hr)?-1:(hr==DXGI_STATUS_OCCLUDED?0:1);
    }
    if(p->chain && !p->read){
        D3D11_TEXTURE2D_DESC d={};
        p->surface->GetDesc(&d);
        d.Usage=D3D11_USAGE_STAGING;d.BindFlags=d.MiscFlags=0;d.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
        if(FAILED(p->device->CreateTexture2D(&d,nullptr,&p->read)))return -1;
    }
    ctx->CopyResource(p->read.Get(),p->surface.Get());
    D3D11_MAPPED_SUBRESOURCE m={};
    if(FAILED(ctx->Map(p->read.Get(),0,D3D11_MAP_READ,0,&m)))return -1;
    for(UINT y=0;y<h;y++) memcpy(pixels+y*stride,(BYTE*)m.pData+y*m.RowPitch,w*4);
    ctx->Unmap(p->read.Get(),0);
    if(p->chain && FAILED(p->chain->Present(1,0)))return -1;
    return 1;
}
API int PresentStats(Optics* p,UINT* counters) {
    DXGI_FRAME_STATISTICS s={};
    if(!p||(!p->chain&&!p->desktop))return E_INVALIDARG;
    HRESULT hr=(p->desktop?p->desktop.Get():p->chain.Get())->GetFrameStatistics(&s);
    if(SUCCEEDED(hr)) {
        counters[0]=s.PresentCount;
        counters[1]=s.PresentRefreshCount;
        counters[2]=s.SyncRefreshCount;
    }
    return hr;
}
