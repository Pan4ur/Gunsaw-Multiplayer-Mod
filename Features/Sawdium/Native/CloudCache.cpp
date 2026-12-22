#include <d3d11.h>
#include <dxgi.h>
#include <wrl/client.h>
#include <cstring>
#include "CloudWinners.h"
#include "CloudVertex.h"
#include "CloudLattice.h"

using Microsoft::WRL::ComPtr;

static constexpr UINT width = 1024, height = 128;

static void Check(HRESULT result)
{
    if (FAILED(result)) throw result;
}

extern "C" __declspec(dllexport) HRESULT GenerateCloudCache(UINT vendor, UINT deviceId, void* a, void* b, void* w) noexcept
{
    try
    {
        ComPtr<IDXGIFactory1> factory;
        Check(CreateDXGIFactory1(IID_PPV_ARGS(&factory)));
        ComPtr<IDXGIAdapter1> adapter;
        for (UINT index = 0;; ++index)
        {
            Check(factory->EnumAdapters1(index, adapter.ReleaseAndGetAddressOf()));
            DXGI_ADAPTER_DESC1 desc{};
            Check(adapter->GetDesc1(&desc));
            if (desc.VendorId == vendor && desc.DeviceId == deviceId) break;
        }

        ComPtr<ID3D11Device> device;
        ComPtr<ID3D11DeviceContext> context;
        Check(D3D11CreateDevice(adapter.Get(), D3D_DRIVER_TYPE_UNKNOWN, nullptr, 0, nullptr, 0,
            D3D11_SDK_VERSION, &device, nullptr, &context));
        ComPtr<ID3D11VertexShader> vertex;
        ComPtr<ID3D11PixelShader> lattice;
        Check(device->CreateVertexShader(CloudVertex, sizeof(CloudVertex), nullptr, &vertex));
        Check(device->CreatePixelShader(CloudLattice, sizeof(CloudLattice), nullptr, &lattice));

        D3D11_TEXTURE2D_DESC desc{};
        desc.Width = width;
        desc.Height = height;
        desc.MipLevels = desc.ArraySize = desc.SampleDesc.Count = 1;
        desc.Format = DXGI_FORMAT_R32G32B32A32_FLOAT;
        desc.BindFlags = D3D11_BIND_RENDER_TARGET;
        std::array<ComPtr<ID3D11Texture2D>, 2> tables;
        std::array<ComPtr<ID3D11RenderTargetView>, 2> views;
        for (size_t i = 0; i < tables.size(); ++i)
        {
            Check(device->CreateTexture2D(&desc, nullptr, &tables[i]));
            Check(device->CreateRenderTargetView(tables[i].Get(), nullptr, &views[i]));
        }
        desc.Usage = D3D11_USAGE_STAGING;
        desc.BindFlags = 0;
        desc.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
        ComPtr<ID3D11Texture2D> staging;
        Check(device->CreateTexture2D(&desc, nullptr, &staging));

        D3D11_VIEWPORT viewport{0, 0, width, height, 0, 1};
        ID3D11RenderTargetView* targets[] = {views[0].Get(), views[1].Get()};
        context->RSSetViewports(1, &viewport);
        context->OMSetRenderTargets(2, targets, nullptr);
        context->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        context->VSSetShader(vertex.Get(), nullptr, 0);
        context->PSSetShader(lattice.Get(), nullptr, 0);
        context->Draw(3, 0);
        context->OMSetRenderTargets(0, nullptr, nullptr);

        std::array<std::vector<std::array<float, 4>>, 2> values;
        for (size_t i = 0; i < tables.size(); ++i)
        {
            values[i].resize(width * height);
            context->CopyResource(staging.Get(), tables[i].Get());
            D3D11_MAPPED_SUBRESOURCE mapped{};
            Check(context->Map(staging.Get(), 0, D3D11_MAP_READ, 0, &mapped));
            for (UINT row = 0; row < height; ++row)
                std::memcpy(values[i].data() + row * width,
                    static_cast<const char*>(mapped.pData) + row * mapped.RowPitch, width * sizeof(values[i][0]));
            context->Unmap(staging.Get(), 0);
        }

        auto winners = FindCloudWinners(values, width, -128, -32, 32);
        std::memcpy(a, values[0].data(), values[0].size() * sizeof(values[0][0]));
        std::memcpy(b, values[1].data(), values[1].size() * sizeof(values[1][0]));
        std::memcpy(w, winners.data(), winners.size() * sizeof(winners[0]));
        return S_OK;
    }
    catch (HRESULT result) { return result; }
    catch (const std::bad_alloc&) { return E_OUTOFMEMORY; }
}
