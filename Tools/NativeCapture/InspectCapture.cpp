#define NOMINMAX
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <wrl/client.h>
#include <cstdio>
#include <cmath>
#include <vector>
using Microsoft::WRL::ComPtr;
#define CHECK(x) do { HRESULT hr = (x); if (FAILED(hr)) { printf("FAIL: line %d HRESULT %08X\n", __LINE__, (unsigned)hr); return 1; } } while(0)
int wmain(int argc, wchar_t** argv) {
    if (argc < 3) return 2;
    CHECK(CoInitializeEx(nullptr, COINIT_MULTITHREADED)); CHECK(MFStartup(MF_VERSION));
    ComPtr<IMFSourceReader> reader;
    ComPtr<IMFAttributes> attributes; CHECK(MFCreateAttributes(&attributes, 1));
    CHECK(attributes->SetUINT32(MF_SOURCE_READER_ENABLE_VIDEO_PROCESSING, TRUE));
    CHECK(MFCreateSourceReaderFromURL(argv[1], attributes.Get(), &reader));
    CHECK(reader->SetStreamSelection(MF_SOURCE_READER_ALL_STREAMS, FALSE));
    CHECK(reader->SetStreamSelection(MF_SOURCE_READER_FIRST_VIDEO_STREAM, TRUE));
    ComPtr<IMFMediaType> type;
    CHECK(MFCreateMediaType(&type)); CHECK(type->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video)); CHECK(type->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_RGB32));
    CHECK(reader->SetCurrentMediaType(MF_SOURCE_READER_FIRST_VIDEO_STREAM, nullptr, type.Get()));
    type.Reset(); CHECK(reader->GetCurrentMediaType(MF_SOURCE_READER_FIRST_VIDEO_STREAM, &type));
    UINT32 width, height; CHECK(MFGetAttributeSize(type.Get(), MF_MT_FRAME_SIZE, &width, &height));
    int frames = 0; LONGLONG previous = -1, end = 0;
    while (true) {
        DWORD flags; LONGLONG time; ComPtr<IMFSample> sample;
        CHECK(reader->ReadSample(MF_SOURCE_READER_FIRST_VIDEO_STREAM, 0, nullptr, &flags, &time, &sample));
        if (flags & MF_SOURCE_READERF_ENDOFSTREAM) break;
        if (!sample) continue;
        if (time <= previous) { printf("FAIL: non-monotonic video timestamps\n"); return 1; }
        previous = time; end = time; frames++;
        if (frames == 1) {
            ComPtr<IMFMediaBuffer> buffer; CHECK(sample->ConvertToContiguousBuffer(&buffer));
            BYTE* pixels; DWORD length = 0; LONG pitch = (LONG)MFGetAttributeUINT32(type.Get(), MF_MT_DEFAULT_STRIDE, width * 4);
            ComPtr<IMF2DBuffer> twoD;
            bool locked2D = SUCCEEDED(buffer.As(&twoD));
            if (locked2D) { CHECK(twoD->Lock2D(&pixels, &pitch)); }
            else { CHECK(buffer->Lock(&pixels, nullptr, &length)); if (length % height == 0 && length / height >= width * 4) pitch = length / height; }
            printf("Decoded RGB pitch %ld for width %u\n", pitch, width);
            FILE* file; _wfopen_s(&file, argv[2], L"wb"); if (!file) return 1;
            BITMAPFILEHEADER header = {}; header.bfType = 0x4d42; header.bfOffBits = sizeof(header) + sizeof(BITMAPINFOHEADER); header.bfSize = header.bfOffBits + width * height * 4;
            BITMAPINFOHEADER info = {}; info.biSize = sizeof(info); info.biWidth = width; info.biHeight = -(LONG)height; info.biPlanes = 1; info.biBitCount = 32; info.biCompression = BI_RGB;
            fwrite(&header, sizeof(header), 1, file); fwrite(&info, sizeof(info), 1, file);
            for (UINT32 y = 0; y < height; y++) fwrite(pixels + y * pitch, width * 4, 1, file);
            fclose(file); if (locked2D) twoD->Unlock2D(); else buffer->Unlock();
        }
    }
    printf("PASS: decoded %d video frames, %ux%u, final timestamp %.3f s\n", frames, width, height, end / 10000000.0);
    reader.Reset(); CHECK(MFCreateSourceReaderFromURL(argv[1], nullptr, &reader));
    CHECK(reader->SetStreamSelection(MF_SOURCE_READER_ALL_STREAMS, FALSE));
    HRESULT selected = reader->SetStreamSelection(MF_SOURCE_READER_FIRST_AUDIO_STREAM, TRUE);
    if (FAILED(selected)) { printf("No audio stream\n"); return frames > 0 ? 0 : 1; }
    type.Reset(); CHECK(MFCreateMediaType(&type)); CHECK(type->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio)); CHECK(type->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM));
    CHECK(reader->SetCurrentMediaType(MF_SOURCE_READER_FIRST_AUDIO_STREAM, nullptr, type.Get()));
    double squares = 0; long long count = 0;
    while (true) {
        DWORD flags; LONGLONG time; ComPtr<IMFSample> sample;
        CHECK(reader->ReadSample(MF_SOURCE_READER_FIRST_AUDIO_STREAM, 0, nullptr, &flags, &time, &sample));
        if (flags & MF_SOURCE_READERF_ENDOFSTREAM) break;
        if (!sample) continue;
        ComPtr<IMFMediaBuffer> buffer; CHECK(sample->ConvertToContiguousBuffer(&buffer)); BYTE* data; DWORD length;
        CHECK(buffer->Lock(&data, nullptr, &length));
        short* pcm = reinterpret_cast<short*>(data);
        for (DWORD i = 0; i < length / 2; i++) { double value = pcm[i] / 32768.0; squares += value * value; count++; }
        CHECK(buffer->Unlock());
    }
    double rms = count > 0 ? sqrt(squares / count) : 0;
    printf("PASS: decoded %lld PCM samples, RMS %.6f\n", count, rms);
    reader.Reset(); MFShutdown(); CoUninitialize();
    return frames > 0 && rms > .001 ? 0 : 1;
}
