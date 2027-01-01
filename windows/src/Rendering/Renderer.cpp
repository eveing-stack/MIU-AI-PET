#include <d3d11.h>
#include "Appearance.h"
#include <wrl/client.h>
#include <new>
#include "miu_stage.h"
using Microsoft::WRL::ComPtr;

struct Renderer : Appearance {
    ComPtr<ID3D11Device> device;
    ComPtr<ID3D11DeviceContext> ctx;
    ComPtr<ID3D11ComputeShader> shader;
    ComPtr<ID3D11Buffer> camera;
    ComPtr<ID3D11Texture2D> output,stage[2];
    ComPtr<ID3D11UnorderedAccessView> view;
    UINT width=0, height=0, pending=0, index=0;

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

    HRESULT init(){
        D3D_FEATURE_LEVEL level=D3D_FEATURE_LEVEL_11_0;
        HRESULT hr=D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,&level,1,
            D3D11_SDK_VERSION,&device,nullptr,&ctx);
        if(FAILED(hr))return hr;
        if(!Appearance::init(device.Get(),ctx.Get())||FAILED(cloudNoise()))return E_FAIL;
        hr=device->CreateComputeShader(cabinCS,sizeof(cabinCS),nullptr,&shader);
        if(FAILED(hr))return hr;
        D3D11_BUFFER_DESC desc={144u,D3D11_USAGE_DEFAULT,D3D11_BIND_CONSTANT_BUFFER};
        hr=device->CreateBuffer(&desc,nullptr,&camera);
        if(FAILED(hr))return hr;
        ctx->CSSetShader(shader.Get(),nullptr,0);
        ctx->CSSetConstantBuffers(0,1,camera.GetAddressOf());
        return S_OK;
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

extern "C" __declspec(dllexport) Renderer* CreateStage36(){
    auto r=new(std::nothrow) Renderer;
    if(r && FAILED(r->init())){delete r;return nullptr;}
    return r;
}
extern "C" __declspec(dllexport) void ReleasePet(Renderer* r){delete r;}

extern "C" __declspec(dllexport) int StageLighting(Renderer* r,const BYTE* bytes,UINT length){
    return r&&r->setMap(r->device.Get(),r->ctx.Get(),bytes,length);
}
// Only completed frames are copied to WPF. A busy GPU must never stall input.
static int draw(Renderer* r,UINT w,UINT h,float* pose,const float* actor,BYTE* pixels,UINT stride){
    if(!actor||!pose||!pixels||w<64||h<64||w>6144||h>6144||stride<w*4)return -1;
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
        if(!r->outfit.render(r->device.Get(),r->ctx.Get(),r->params.Get(),actor,r->outfit.main,Miu::Camera::Cabin,pose))return -1;
        r->ctx->UpdateSubresource(r->camera.Get(),0,nullptr,pose,0,0);
        r->ctx->Dispatch((w+7)/8,(h+7)/8,1);
        r->ctx->CopyResource(r->stage[(r->index+r->pending)%2].Get(),r->output.Get());
        r->ctx->Flush();++r->pending;
    }
    return ready;
}
extern "C" __declspec(dllexport) int RenderStage36(Renderer* r,UINT w,UINT h,float* pose,const float* actor,BYTE* pixels,UINT stride){
    return r?draw(r,w,h,pose,actor,pixels,stride):-1;
}

