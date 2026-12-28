#include <d3d11.h>
#include <dxgi1_2.h>
#include <dcomp.h>
#include "miu_vs.h"
#include "miu_ps.h"
#include <wrl/client.h>
#include <new>
#include "miu_shader.h"
#include "miu_stage.h"
using Microsoft::WRL::ComPtr;

struct Renderer {
    ComPtr<ID3D11Device> device;
    ComPtr<ID3D11DeviceContext> ctx;
    ComPtr<ID3D11ComputeShader> shader;
    ComPtr<ID3D11Buffer> params;
    ComPtr<ID3D11Texture2D> output,stage[2];
    ComPtr<ID3D11UnorderedAccessView> view;
    UINT width=0, height=0, pending=0, index=0;
    bool scene=false;

    HRESULT cloudNoise(){
        // A periodic 3D field with hardware trilinear filtering. The context owns both bindings.
        constexpr UINT n=128;
        auto bytes=new(std::nothrow) BYTE[n*n*n];
        if(!bytes)return E_OUTOFMEMORY;
        UINT seed=0x371ba817;
        for(UINT i=0;i<n*n*n;i++){
            seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
            bytes[i]=(BYTE)(seed>>24);
        }
        D3D11_TEXTURE3D_DESC desc={n,n,n,1,DXGI_FORMAT_R8_UNORM,D3D11_USAGE_IMMUTABLE,D3D11_BIND_SHADER_RESOURCE};
        D3D11_SUBRESOURCE_DATA data={bytes,n,n*n};
        ComPtr<ID3D11Texture3D> field;
        HRESULT hr=device->CreateTexture3D(&desc,&data,&field);
        delete[] bytes;
        if(FAILED(hr))return hr;
        ComPtr<ID3D11ShaderResourceView> srv;
        hr=device->CreateShaderResourceView(field.Get(),nullptr,&srv);
        if(FAILED(hr))return hr;
        D3D11_SAMPLER_DESC smp={};
        smp.Filter=D3D11_FILTER_MIN_MAG_MIP_LINEAR;
        smp.AddressU=smp.AddressV=smp.AddressW=D3D11_TEXTURE_ADDRESS_WRAP;
        smp.ComparisonFunc=D3D11_COMPARISON_NEVER;smp.MaxAnisotropy=1;
        ComPtr<ID3D11SamplerState> sampler;
        hr=device->CreateSamplerState(&smp,&sampler);
        if(FAILED(hr))return hr;
        ctx->CSSetShaderResources(0,1,srv.GetAddressOf());
        ctx->CSSetSamplers(0,1,sampler.GetAddressOf());
        return S_OK;
    }

    HRESULT init(bool cabin=false){
        scene=cabin;
        D3D_FEATURE_LEVEL level=D3D_FEATURE_LEVEL_11_0;
        HRESULT hr=D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,&level,1,
            D3D11_SDK_VERSION,&device,nullptr,&ctx);
        if(FAILED(hr))return hr;
        if(scene && FAILED(cloudNoise()))return E_FAIL;
        hr=device->CreateComputeShader(scene?cabinCS:miu,scene?sizeof(cabinCS):sizeof(miu),nullptr,&shader);
        if(FAILED(hr))return hr;
        D3D11_BUFFER_DESC desc={scene?144u:112u,D3D11_USAGE_DEFAULT,D3D11_BIND_CONSTANT_BUFFER};
        hr=device->CreateBuffer(&desc,nullptr,&params);
        if(FAILED(hr))return hr;
        ctx->CSSetShader(shader.Get(),nullptr,0);
        ctx->CSSetConstantBuffers(0,1,params.GetAddressOf());
        return S_OK;
    }

    // The compositor owns the transparent visual on the same HWND as the WPF pet.
    // Desktop frames are presented without loading the pixels into system memory.
    ComPtr<IDCompositionDevice> compositor;
    ComPtr<IDCompositionTarget> window;
    ComPtr<IDCompositionVisual> visual;
    ComPtr<IDXGIFactory2> factory;
    ComPtr<IDXGISwapChain1> chain;
    ComPtr<ID3D11Texture2D> texture;
    ComPtr<ID3D11RenderTargetView> target;
    ComPtr<ID3D11VertexShader> vs;
    ComPtr<ID3D11PixelShader> ps;
    UINT sharedWidth=0, windowWidth=0, windowHeight=0, busyFrames=0;
    void detach(){
        if(window){
            window->SetRoot(nullptr);
            compositor->Commit();
        }
        window.Reset();visual.Reset();compositor.Reset();factory.Reset();
        ctx->OMSetRenderTargets(0,nullptr,nullptr);
        target.Reset();texture.Reset();chain.Reset();sharedWidth=0;
    }
    ~Renderer(){if(compositor)detach();}
    HRESULT attach(HWND hwnd){
        ComPtr<IDXGIDevice1> dxgi;
        ComPtr<IDXGIAdapter> adapter;
        if(FAILED(device.As(&dxgi))||FAILED(dxgi->GetAdapter(&adapter))||
           FAILED(adapter->GetParent(IID_PPV_ARGS(&factory))))return E_FAIL;
        dxgi->SetMaximumFrameLatency(2);
        if(FAILED(DCompositionCreateDevice(dxgi.Get(),IID_PPV_ARGS(&compositor)))||
           FAILED(compositor->CreateTargetForHwnd(hwnd,TRUE,&window))||
           FAILED(compositor->CreateVisual(&visual))||
           FAILED(window->SetRoot(visual.Get())))return E_FAIL;
        if(FAILED(device->CreateVertexShader(petVS,sizeof(petVS),nullptr,&vs))||
           FAILED(device->CreatePixelShader(petPS,sizeof(petPS),nullptr,&ps)))return E_FAIL;
        ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        ctx->VSSetShader(vs.Get(),nullptr,0);
        ctx->PSSetShader(ps.Get(),nullptr,0);
        ctx->PSSetConstantBuffers(0,1,params.GetAddressOf());
        return S_OK;
    }
    HRESULT share(HWND hwnd,UINT size,UINT w,UINT h){
        if(!compositor && FAILED(attach(hwnd)))return E_FAIL;
        if(size!=sharedWidth){
            ctx->OMSetRenderTargets(0,nullptr,nullptr);
            target.Reset();texture.Reset();chain.Reset();
            DXGI_SWAP_CHAIN_DESC1 desc={};
            desc.Width=desc.Height=size;
            desc.Format=DXGI_FORMAT_B8G8R8A8_UNORM;
            desc.SampleDesc.Count=1;
            desc.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT;
            desc.BufferCount=3;
            desc.SwapEffect=DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
            desc.AlphaMode=DXGI_ALPHA_MODE_PREMULTIPLIED;
            if(FAILED(factory->CreateSwapChainForComposition(device.Get(),&desc,nullptr,&chain))||
               FAILED(chain->GetBuffer(0,IID_PPV_ARGS(&texture)))||
               FAILED(device->CreateRenderTargetView(texture.Get(),nullptr,&target))||
               FAILED(visual->SetContent(chain.Get())))return E_FAIL;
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
    void paint(){
        ctx->OMSetRenderTargets(1,target.GetAddressOf(),nullptr);
        ctx->Draw(3,0);
    }

    HRESULT resize(UINT w,UINT h){
        width=0;pending=0;index=0;
        ID3D11UnorderedAccessView* empty=nullptr;
        ctx->CSSetUnorderedAccessViews(0,1,&empty,nullptr);
        D3D11_TEXTURE2D_DESC tex={w,h,1,1,DXGI_FORMAT_R8G8B8A8_UNORM,{1,0},
                                D3D11_USAGE_DEFAULT,D3D11_BIND_UNORDERED_ACCESS};
        HRESULT hr=device->CreateTexture2D(&tex,nullptr,output.ReleaseAndGetAddressOf());
        if(FAILED(hr))return hr;
        hr=device->CreateUnorderedAccessView(output.Get(),nullptr,view.ReleaseAndGetAddressOf());
        if(FAILED(hr))return hr;
        tex.Usage=D3D11_USAGE_STAGING;tex.BindFlags=0;tex.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
        for(auto& staging:stage){
            hr=device->CreateTexture2D(&tex,nullptr,staging.ReleaseAndGetAddressOf());
            if(FAILED(hr))return hr;
        }
        ctx->CSSetUnorderedAccessViews(0,1,view.GetAddressOf(),nullptr);
        width=w;height=h;
        return S_OK;
    }
};

extern "C" __declspec(dllexport) Renderer* CreatePet28(){
    auto r=new(std::nothrow) Renderer;
    if(r && FAILED(r->init())){delete r;return nullptr;}
    return r;
}
extern "C" __declspec(dllexport) Renderer* CreateStage36(){
    auto r=new(std::nothrow) Renderer;
    if(r && FAILED(r->init(true))){delete r;return nullptr;}
    return r;
}
extern "C" __declspec(dllexport) void ReleasePet(Renderer* r){delete r;}

extern "C" __declspec(dllexport) int PaintPet28(Renderer* r,HWND hwnd,UINT size,UINT w,UINT h,float* pose){
    if(!r||r->scene||!hwnd||!pose||size<64||size>6144||!w||!h)return -1;
    if((size!=r->sharedWidth||w!=r->windowWidth||h!=r->windowHeight)&&FAILED(r->share(hwnd,size,w,h))){
        r->detach();return -1;
    }
    r->ctx->UpdateSubresource(r->params.Get(),0,nullptr,pose,0,0);
    r->paint();
    HRESULT hr=r->chain->Present(0,DXGI_PRESENT_DO_NOT_WAIT);
    if(hr==DXGI_ERROR_WAS_STILL_DRAWING&&++r->busyFrames<90)return 0;
    r->busyFrames=0;
    if(FAILED(hr)){r->detach();return -1;}
    return 1;
}

// Render the current pose into the next swap buffer for an explicit snapshot.
extern "C" __declspec(dllexport) int SnapshotPet(Renderer* r,UINT size,BYTE* pixels,UINT stride,float* pose){
    if(!r||r->scene||!pose||!pixels||!size||size!=r->sharedWidth||stride<size*4)return 0;
    D3D11_TEXTURE2D_DESC desc;
    r->texture->GetDesc(&desc);
    desc.Usage=D3D11_USAGE_STAGING;desc.BindFlags=desc.MiscFlags=0;desc.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
    ComPtr<ID3D11Texture2D> snapshot;
    if(FAILED(r->device->CreateTexture2D(&desc,nullptr,&snapshot)))return 0;
    r->ctx->UpdateSubresource(r->params.Get(),0,nullptr,pose,0,0);
    r->paint();
    r->ctx->CopyResource(snapshot.Get(),r->texture.Get());
    D3D11_MAPPED_SUBRESOURCE map={};
    if(FAILED(r->ctx->Map(snapshot.Get(),0,D3D11_MAP_READ,0,&map)))return 0;
    for(UINT y=0;y<size;y++)memcpy(pixels+y*stride,(BYTE*)map.pData+y*map.RowPitch,size*4);
    r->ctx->Unmap(snapshot.Get(),0);
    return 1;
}

// Only completed frames are copied to WPF. A busy GPU must never stall input.
static int draw(Renderer* r,UINT w,UINT h,float* pose,BYTE* pixels,UINT stride){
    if(!pose||!pixels||w<64||h<64||w>6144||h>6144||stride<w*4)return -1;
    if((w!=r->width||h!=r->height) && FAILED(r->resize(w,h)))return -1;
    int ready=0;
    if(r->pending){
        auto src=r->stage[r->index].Get();
        D3D11_MAPPED_SUBRESOURCE map={};
        HRESULT hr=r->ctx->Map(src,0,D3D11_MAP_READ,D3D11_MAP_FLAG_DO_NOT_WAIT,&map);
        if(SUCCEEDED(hr)){
            for(UINT y=0;y<h;y++)
                memcpy(pixels+y*stride,(BYTE*)map.pData+y*map.RowPitch,w*4);
            r->ctx->Unmap(src,0);
            r->index^=1;--r->pending;ready=1;
        }else if(hr!=DXGI_ERROR_WAS_STILL_DRAWING)return -1;
    }
    if(r->pending<2){
        r->ctx->UpdateSubresource(r->params.Get(),0,nullptr,pose,0,0);
        r->ctx->Dispatch((w+7)/8,(h+7)/8,1);
        r->ctx->CopyResource(r->stage[(r->index+r->pending)%2].Get(),r->output.Get());
        r->ctx->Flush();++r->pending;
    }
    return ready;
}
extern "C" __declspec(dllexport) int RenderPet28(Renderer* r,UINT size,float* pose,BYTE* pixels,UINT stride){
    return r&&!r->scene?draw(r,size,size,pose,pixels,stride):-1;
}
extern "C" __declspec(dllexport) int RenderStage36(Renderer* r,UINT w,UINT h,float* pose,BYTE* pixels,UINT stride){
    return r&&r->scene?draw(r,w,h,pose,pixels,stride):-1;
}
