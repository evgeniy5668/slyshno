#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <shlobj.h>
#include <filesystem>
#include <string>
#include <fstream>
namespace fs=std::filesystem;
using namespace std;
constexpr UINT trayEvent=WM_APP+9;
UINT taskbar;
NOTIFYICONDATAW ni{};
fs::path base;
HANDLE child=nullptr;
bool hotkey=false,testing=false,panelKey=false;

int panelShortcut(){
    wchar_t path[MAX_PATH];
    if(FAILED(SHGetFolderPathW(nullptr,CSIDL_LOCAL_APPDATA,nullptr,0,path)))return 0;
    int packed=0;
    ifstream in(fs::path(path)/L"Slyshno"/L"panel.key");
    if(!(in>>packed))return 3*256+'S';
    int mods=packed>>8,key=packed&255;
    if((mods!=3 && mods!=6 && mods!=7) || (mods==3 && key=='R'))return 0;
    return (key>='A' && key<='Z') || (key>='0' && key<='9') ? packed:0;
}

void hideIcon(HWND window){
    if(hotkey)UnregisterHotKey(window,1);
    if(panelKey)UnregisterHotKey(window,2);
    panelKey=false;hotkey=false;
    Shell_NotifyIconW(NIM_DELETE,&ni);
}
void showIcon(HWND window){
    if(child)return;
    ni.cbSize=sizeof(ni);
    ni.hWnd=window;ni.uID=1;ni.uFlags=NIF_MESSAGE|NIF_TIP|NIF_ICON;
    ni.uCallbackMessage=trayEvent;
    ni.hIcon=LoadIconW(GetModuleHandle(nullptr),MAKEINTRESOURCE(1));
    if(!testing && !hotkey)hotkey=RegisterHotKey(window,1,MOD_CONTROL|MOD_ALT|MOD_NOREPEAT,'R');
    if(!testing && !panelKey){
        int packed=panelShortcut();
        if(packed)panelKey=RegisterHotKey(window,2,(packed>>8)|MOD_NOREPEAT,packed&255);
    }
    wcscpy_s(ni.szTip,hotkey?L"Слышно  ·  Ctrl + Alt + R":L"Слышно  ·  сочетание клавиш занято");
    if(!Shell_NotifyIconW(NIM_ADD,&ni))SetTimer(window,3,2000,nullptr);
    else KillTimer(window,3);
}

void launch(HWND window,wstring mode){
    if(child)return;
    hideIcon(window);
    auto panel=base/L"Panel.exe";
    wstring cmd=L"\""+panel.wstring()+L"\" --session "+mode;
    STARTUPINFOW startup{sizeof(startup)};
    PROCESS_INFORMATION process{};
    if(CreateProcessW(panel.c_str(),cmd.data(),nullptr,nullptr,FALSE,0,nullptr,base.c_str(),&startup,&process)){
        child=process.hProcess;
        CloseHandle(process.hThread);
        SetTimer(window,1,300,nullptr);
    }else{
        showIcon(window);
        MessageBoxW(window,L"Не удалось открыть Panel.exe. Проверьте комплект приложения.",L"Слышно",MB_ICONWARNING);
    }
}
LRESULT CALLBACK proc(HWND window,UINT msg,WPARAM w,LPARAM l){
    if(msg==taskbar && taskbar){showIcon(window);return 0;}
    switch(msg){
    case WM_TIMER:
        if(w==3){showIcon(window);return 0;}
        if(w==2){DestroyWindow(window);return 0;}
        if(child && WaitForSingleObject(child,0)==WAIT_OBJECT_0){
            DWORD code=0;GetExitCodeProcess(child,&code);CloseHandle(child);child=nullptr;
            KillTimer(window,1);
            if(code==20)DestroyWindow(window);
            else showIcon(window);
        }
        return 0;
    case WM_HOTKEY:
        if(w==1)launch(window,L"--toggle");
        if(w==2)launch(window,L"--open");
        return 0;
    case WM_CLOSE:
        if(!child)DestroyWindow(window);
        return 0;
    case trayEvent:
        if(l==WM_LBUTTONUP)launch(window,L"--open");
        if(l==WM_RBUTTONUP){
            POINT pos;GetCursorPos(&pos);
            HMENU menu=CreatePopupMenu();
            AppendMenuW(menu,MF_STRING,1,L"Открыть Слышно");
            AppendMenuW(menu,MF_STRING,2,L"Начать запись");
            AppendMenuW(menu,MF_STRING,3,L"Настройки");
            AppendMenuW(menu,MF_STRING,5,L"Фрагменты встреч");
            AppendMenuW(menu,MF_SEPARATOR,0,nullptr);
            AppendMenuW(menu,MF_STRING,4,L"Выход");
            SetForegroundWindow(window);
            int action=TrackPopupMenu(menu,TPM_RETURNCMD|TPM_RIGHTBUTTON,pos.x,pos.y,0,window,nullptr);
            DestroyMenu(menu);
            if(action==5){
                wchar_t data[MAX_PATH];
                SHGetFolderPathW(nullptr,CSIDL_LOCAL_APPDATA,nullptr,0,data);
                auto queue=fs::path(data)/L"Slyshno"/L"Queue";
                ShellExecuteW(window,L"open",queue.c_str(),nullptr,nullptr,SW_SHOW);
            }
            if(action==4)DestroyWindow(window);
            if(action>=1 && action<=3)launch(window,action==1?L"--open":action==2?L"--toggle":L"--settings");
        }
        return 0;
    case WM_DESTROY:hideIcon(window);PostQuitMessage(0);return 0;
    }
    return DefWindowProcW(window,msg,w,l);
}
int WINAPI wWinMain(HINSTANCE instance,HINSTANCE,LPWSTR args,int){
    testing=wstring(args)==L"--measure";
    wchar_t file[32768];GetModuleFileNameW(nullptr,file,32768);base=fs::path(file).parent_path();
    if(wstring(args)==L"--preview"){
        auto app=base/L"Panel.exe";
        STARTUPINFOW si{sizeof(si)};PROCESS_INFORMATION pi{};
        wstring cmd=L"\""+app.wstring()+L"\" --preview";
        if(!CreateProcessW(app.c_str(),cmd.data(),nullptr,nullptr,FALSE,0,nullptr,nullptr,&si,&pi))return 1;
        CloseHandle(pi.hThread);WaitForSingleObject(pi.hProcess,INFINITE);
        DWORD code;GetExitCodeProcess(pi.hProcess,&code);CloseHandle(pi.hProcess);return (int)code;
    }
    HANDLE guard=CreateMutexW(nullptr,FALSE,testing?nullptr:L"Local\\Slyshno.Meetings");
    if(!guard || (!testing && GetLastError()==ERROR_ALREADY_EXISTS)){
        MessageBoxW(nullptr,L"Слышно уже работает. Откройте значок в трее.",L"Слышно",MB_OK);
        return 0;
    }
    taskbar=RegisterWindowMessageW(L"TaskbarCreated");
    WNDCLASSW cls{};cls.lpfnWndProc=proc;cls.hInstance=instance;cls.lpszClassName=L"SlyshnoTray";
    RegisterClassW(&cls);
    HWND window=CreateWindowW(cls.lpszClassName,L"Слышно",WS_POPUP,0,0,0,0,nullptr,nullptr,instance,nullptr);
    if(!window)return 1;
    if(testing){showIcon(window);SetTimer(window,2,4500,nullptr);}
    else {
        wchar_t data[MAX_PATH];
        SHGetFolderPathW(nullptr,CSIDL_LOCAL_APPDATA,nullptr,0,data);
        fs::path home=fs::path(data)/L"Slyshno";
        error_code ec;
        bool needsPanel=!fs::exists(home/L"settings",ec);
        for(auto& d:fs::directory_iterator(home/L"Queue",ec)){
            if(fs::exists(d.path()/L"info",ec) && !fs::exists(d.path()/L"done",ec)){needsPanel=true;break;}
        }
        if(needsPanel)launch(window,L"--open");else showIcon(window);
    }
    MSG m;
    while(GetMessageW(&m,nullptr,0,0)>0){TranslateMessage(&m);DispatchMessageW(&m);}
    CloseHandle(guard);
    return 0;
}
