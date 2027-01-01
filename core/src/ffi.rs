//! C ABI used by the macOS and Windows apps.

use std::ffi::{CStr, CString};
use std::os::raw::c_char;
use std::ptr;

use crate::engine::{Action, Engine};
use crate::layout::Layout;

fn cstr_to_str<'a>(p: *const c_char) -> &'a str {
    if p.is_null() {
        return "";
    }
    unsafe { CStr::from_ptr(p) }.to_str().unwrap_or("")
}

fn string_to_c(s: String) -> *mut c_char {
    CString::new(s)
        .map(|c| c.into_raw())
        .unwrap_or(ptr::null_mut())
}

fn action_ptr(action: Action) -> *mut c_char {
    string_to_c(action.to_json())
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_new() -> *mut Engine {
    Box::into_raw(Box::new(Engine::new()))
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_free(engine: *mut Engine) {
    if !engine.is_null() {
        unsafe {
            drop(Box::from_raw(engine));
        }
    }
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_set_enabled(engine: *mut Engine, enabled: i32) {
    if let Some(e) = unsafe { engine.as_mut() } {
        e.set_enabled(enabled != 0);
    }
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_set_sensitivity(engine: *mut Engine, sensitivity: i32) {
    if let Some(e) = unsafe { engine.as_mut() } {
        e.set_sensitivity(sensitivity.clamp(1, 5) as u8);
    }
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_set_layout(engine: *mut Engine, layout: i32) {
    if let Some(e) = unsafe { engine.as_mut() } {
        e.set_layout(Layout::from_i32(layout));
    }
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_reset(engine: *mut Engine) {
    if let Some(e) = unsafe { engine.as_mut() } {
        e.reset();
    }
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_on_char(engine: *mut Engine, utf8: *const c_char) -> *mut c_char {
    let Some(e) = (unsafe { engine.as_mut() }) else {
        return action_ptr(Action::None);
    };
    let s = cstr_to_str(utf8);
    let mut last = Action::None;
    for ch in s.chars() {
        last = e.on_char(ch);
        if !matches!(last, Action::None) {
            break;
        }
    }
    action_ptr(last)
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_disarm_undo(engine: *mut Engine) {
    if let Some(e) = unsafe { engine.as_mut() } {
        e.disarm_undo();
    }
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_on_backspace(engine: *mut Engine) -> *mut c_char {
    let Some(e) = (unsafe { engine.as_mut() }) else {
        return action_ptr(Action::None);
    };
    action_ptr(e.on_backspace())
}

#[no_mangle]
pub extern "C" fn autoswitch_engine_convert_last(engine: *mut Engine) -> *mut c_char {
    let Some(e) = (unsafe { engine.as_mut() }) else {
        return action_ptr(Action::None);
    };
    action_ptr(e.convert_last())
}

#[no_mangle]
pub extern "C" fn autoswitch_convert_selection(text: *const c_char, layout: i32) -> *mut c_char {
    let s = cstr_to_str(text);
    action_ptr(Engine::convert_selected(s, Layout::from_i32(layout)))
}

#[no_mangle]
pub extern "C" fn autoswitch_map_text(text: *const c_char, from_layout: i32) -> *mut c_char {
    let s = cstr_to_str(text);
    let from = Layout::from_i32(from_layout);
    string_to_c(crate::layout::convert_text(s, from, from.other()))
}

#[no_mangle]
pub extern "C" fn autoswitch_string_free(s: *mut c_char) {
    if !s.is_null() {
        unsafe {
            drop(CString::from_raw(s));
        }
    }
}
