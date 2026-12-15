//! The onnxruntime that is already inside the static sherpa-onnx libraries (1.28.2 in 1.13.8),
//! reached through its C API. There's no second copy, no download and no DLL.
//! The function table (OrtApi) only grows, so each function keeps its slot for good. The slots below
//! date from API version 1 and were read from onnxruntime_c_api.h 1.28.2 (offsetof / pointer size).
#![allow(dead_code)]
use std::ffi::{c_char, c_void, CStr, CString};

type Status = *mut c_void; // OrtStatus*, null = success
#[repr(C)]
struct ApiBase {
    get_api: unsafe extern "system" fn(u32) -> *const *const c_void,
    get_version_string: unsafe extern "system" fn() -> *const c_char,
}
unsafe extern "system" {
    // x64: OrtGetApiBase; x86: _OrtGetApiBase@0 (stdcall); "system" picks the right one.
    fn OrtGetApiBase() -> *const ApiBase;
}

// Slots in OrtApi.
const GET_ERROR_MESSAGE: usize = 2;
const CREATE_ENV: usize = 3;
const CREATE_SESSION_FROM_ARRAY: usize = 8;
const RUN: usize = 9;
const SESSION_GET_INPUT_COUNT: usize = 30;
const SESSION_GET_INPUT_NAME: usize = 36;
const CREATE_SESSION_OPTIONS: usize = 10;
const SET_GRAPH_OPT_LEVEL: usize = 23;
const SET_INTRA_THREADS: usize = 24;
const SET_INTER_THREADS: usize = 25;
const CREATE_TENSOR_WITH_DATA: usize = 49;
const GET_TENSOR_MUTABLE_DATA: usize = 51;
const GET_SHAPE_ELEMENT_COUNT: usize = 64;
const GET_TENSOR_TYPE_AND_SHAPE: usize = 65;
const CREATE_CPU_MEMORY_INFO: usize = 69;
const ALLOCATOR_FREE: usize = 76;
const GET_ALLOCATOR_WITH_DEFAULT_OPTIONS: usize = 78;
const RELEASE_ENV: usize = 92;
const RELEASE_STATUS: usize = 93;
const RELEASE_MEMORY_INFO: usize = 94;
const RELEASE_SESSION: usize = 95;
const RELEASE_VALUE: usize = 96;
const RELEASE_TYPE_AND_SHAPE: usize = 99;
const RELEASE_SESSION_OPTIONS: usize = 100;

const ONNX_FLOAT: i32 = 1;
const ONNX_INT64: i32 = 7;

pub struct Api(*const *const c_void);
unsafe impl Send for Api {}
unsafe impl Sync for Api {}

macro_rules! f {
    ($api:expr, $slot:expr, fn($($t:ty),*) -> $r:ty) => {
        std::mem::transmute::<*const c_void, unsafe extern "system" fn($($t),*) -> $r>(*$api.0.add($slot))
    };
}

impl Api {
    pub fn get() -> Option<Api> {
        unsafe {
            let base = OrtGetApiBase();
            if base.is_null() { return None; }
            let api = ((*base).get_api)(1);
            (!api.is_null()).then_some(Api(api))
        }
    }
    /// (0.23.3) The table, got once per process.
    pub fn shared() -> Option<&'static Api> {
        static API: std::sync::OnceLock<Option<Api>> = std::sync::OnceLock::new();
        API.get_or_init(Api::get).as_ref()
    }
    pub fn version() -> String {
        unsafe { CStr::from_ptr(((*OrtGetApiBase()).get_version_string)()).to_string_lossy().into_owned() }
    }
    unsafe fn check(&self, s: Status) -> Result<(), String> {
        if s.is_null() { return Ok(()); }
        let msg = unsafe { CStr::from_ptr(f!(self, GET_ERROR_MESSAGE, fn(Status) -> *const c_char)(s)).to_string_lossy().into_owned() };
        unsafe { f!(self, RELEASE_STATUS, fn(Status) -> ())(s) };
        Err(msg)
    }
}

pub struct Session<'a> { api: &'a Api, env: *mut c_void, session: *mut c_void, mem: *mut c_void }
// (0.23.3) onnxruntime's Run may be called on one session from several threads at once; the engine runs
// one sentence at a time per model anyway (Model::busy).
unsafe impl Send for Session<'_> {}
unsafe impl Sync for Session<'_> {}

impl<'a> Session<'a> {
    /// `model` is the .onnx file's bytes (extra outputs may be appended to them first).
    pub fn new(api: &'a Api, model: &[u8], threads: i32) -> Result<Self, String> {
        unsafe {
            let mut env = std::ptr::null_mut();
            let name = CString::new("modern-voices").unwrap();
            api.check(f!(api, CREATE_ENV, fn(i32, *const c_char, *mut *mut c_void) -> Status)(3, name.as_ptr(), &mut env))?;
            let mut opts = std::ptr::null_mut();
            api.check(f!(api, CREATE_SESSION_OPTIONS, fn(*mut *mut c_void) -> Status)(&mut opts))?;
            // As sherpa-onnx sets them (session.cc): intra and inter threads, all graph optimisations (99).
            api.check(f!(api, SET_INTRA_THREADS, fn(*mut c_void, i32) -> Status)(opts, threads))?;
            api.check(f!(api, SET_INTER_THREADS, fn(*mut c_void, i32) -> Status)(opts, threads))?;
            api.check(f!(api, SET_GRAPH_OPT_LEVEL, fn(*mut c_void, i32) -> Status)(opts, 99))?;
            let mut session = std::ptr::null_mut();
            let r = api.check(f!(api, CREATE_SESSION_FROM_ARRAY, fn(*mut c_void, *const c_void, usize, *mut c_void, *mut *mut c_void) -> Status)(
                env, model.as_ptr() as _, model.len(), opts, &mut session));
            f!(api, RELEASE_SESSION_OPTIONS, fn(*mut c_void) -> ())(opts);
            r?;
            let mut mem = std::ptr::null_mut();
            api.check(f!(api, CREATE_CPU_MEMORY_INFO, fn(i32, i32, *mut *mut c_void) -> Status)(0, 0, &mut mem))?; // arena, default
            Ok(Session { api, env, session, mem })
        }
    }

    /// (0.23.3) The model's input names, in order (sherpa-onnx gives the speaker only to a model whose 4th is "sid").
    pub fn input_names(&self) -> Result<Vec<String>, String> {
        unsafe {
            let mut count = 0usize;
            self.api.check(f!(self.api, SESSION_GET_INPUT_COUNT, fn(*mut c_void, *mut usize) -> Status)(self.session, &mut count))?;
            let mut alloc = std::ptr::null_mut();
            // The default allocator belongs to onnxruntime: never released.
            self.api.check(f!(self.api, GET_ALLOCATOR_WITH_DEFAULT_OPTIONS, fn(*mut *mut c_void) -> Status)(&mut alloc))?;
            let mut names = Vec::with_capacity(count);
            for i in 0..count {
                let mut name: *mut c_char = std::ptr::null_mut();
                self.api.check(f!(self.api, SESSION_GET_INPUT_NAME, fn(*mut c_void, usize, *mut c_void, *mut *mut c_char) -> Status)(
                    self.session, i, alloc, &mut name))?;
                names.push(CStr::from_ptr(name).to_string_lossy().into_owned());
                let _ = self.api.check(f!(self.api, ALLOCATOR_FREE, fn(*mut c_void, *mut c_void) -> Status)(alloc, name as _));
            }
            Ok(names)
        }
    }

    unsafe fn tensor<T>(&self, data: &mut [T], shape: &[i64], ty: i32) -> Result<*mut c_void, String> {
        let mut v = std::ptr::null_mut();
        unsafe {
            self.api.check(f!(self.api, CREATE_TENSOR_WITH_DATA, fn(*mut c_void, *mut c_void, usize, *const i64, usize, i32, *mut *mut c_void) -> Status)(
                self.mem, data.as_mut_ptr() as _, std::mem::size_of_val(data), shape.as_ptr(), shape.len(), ty, &mut v))?;
        }
        Ok(v)
    }

    unsafe fn floats(&self, v: *mut c_void) -> Result<Vec<f32>, String> {
        unsafe {
            let mut info = std::ptr::null_mut();
            self.api.check(f!(self.api, GET_TENSOR_TYPE_AND_SHAPE, fn(*mut c_void, *mut *mut c_void) -> Status)(v, &mut info))?;
            let mut n = 0usize;
            let r = self.api.check(f!(self.api, GET_SHAPE_ELEMENT_COUNT, fn(*mut c_void, *mut usize) -> Status)(info, &mut n));
            f!(self.api, RELEASE_TYPE_AND_SHAPE, fn(*mut c_void) -> ())(info);
            r?;
            let mut p = std::ptr::null_mut();
            self.api.check(f!(self.api, GET_TENSOR_MUTABLE_DATA, fn(*mut c_void, *mut *mut c_void) -> Status)(v, &mut p))?;
            Ok(std::slice::from_raw_parts(p as *const f32, n).to_vec())
        }
    }

    /// Runs a Piper model on one sentence's ids. Returns the audio and, when the model has had its Ceil
    /// output appended (`ceil`: that output's name, `ceil_output_name`), the frames per id (each frame is 256 samples).
    pub fn piper(&self, ids: &[i64], sid: Option<i64>, noise: f32, length: f32, noise_w: f32, ceil: Option<&CStr>)
        -> Result<(Vec<f32>, Vec<f32>), String> {
        unsafe {
            let mut ids = ids.to_vec();
            let mut lens = [ids.len() as i64];
            let mut scales = [noise, length, noise_w];
            let mut sid_v = [sid.unwrap_or(0)];
            let mut inputs = vec![
                self.tensor(&mut ids, &[1, lens[0]], ONNX_INT64)?,
                self.tensor(&mut lens, &[1], ONNX_INT64)?,
                self.tensor(&mut scales, &[3], ONNX_FLOAT)?,
            ];
            let mut names = vec![c"input".as_ptr(), c"input_lengths".as_ptr(), c"scales".as_ptr()];
            if sid.is_some() {
                inputs.push(self.tensor(&mut sid_v, &[1], ONNX_INT64)?);
                names.push(c"sid".as_ptr());
            }
            let outs = match ceil { Some(name) => vec![c"output".as_ptr(), name.as_ptr()], None => vec![c"output".as_ptr()] };
            let mut results = vec![std::ptr::null_mut::<c_void>(); outs.len()];
            let r = self.api.check(f!(self.api, RUN, fn(*mut c_void, *const c_void, *const *const c_char, *const *mut c_void, usize,
                *const *const c_char, usize, *mut *mut c_void) -> Status)(
                self.session, std::ptr::null(), names.as_ptr(), inputs.as_ptr(), inputs.len(), outs.as_ptr(), outs.len(), results.as_mut_ptr()));
            for v in inputs { f!(self.api, RELEASE_VALUE, fn(*mut c_void) -> ())(v); }
            r?;
            let audio = self.floats(results[0]);
            let frames = if ceil.is_some() { self.floats(results[1]) } else { Ok(Vec::new()) };
            for v in results { f!(self.api, RELEASE_VALUE, fn(*mut c_void) -> ())(v); }
            Ok((audio?, frames?))
        }
    }
}

impl Drop for Session<'_> {
    fn drop(&mut self) {
        unsafe {
            f!(self.api, RELEASE_MEMORY_INFO, fn(*mut c_void) -> ())(self.mem);
            f!(self.api, RELEASE_SESSION, fn(*mut c_void) -> ())(self.session);
            f!(self.api, RELEASE_ENV, fn(*mut c_void) -> ())(self.env);
        }
    }
}

/// The model's bytes with `name` (its Ceil step's output, `ceil_output_name`) added as a graph output: protobuf
/// merges an appended ModelProto { graph (7) { output (12) { name (1): name } } }.
pub fn with_ceil_output(mut model: Vec<u8>, name: &str) -> Vec<u8> {
    let field = |key: u8, body: &[u8]| -> Vec<u8> {
        let mut out = vec![key];
        let mut n = body.len();
        loop {
            let byte = (n & 0x7f) as u8;
            n >>= 7;
            if n == 0 { out.push(byte); break; }
            out.push(byte | 0x80);
        }
        out.extend_from_slice(body);
        out
    };
    model.extend_from_slice(&field(0x3a, &field(0x62, &field(0x0a, name.as_bytes()))));
    model
}

/// (0.23.10) The name of the output of a model's Ceil step (each phoneme's length in frames): "/Ceil_output_0" in
/// most Piper voices, "w_ceil" in older exports (Ryan HQ, en_US-ryan-high: with the exact-timing switch on it
/// wouldn't load: "Graph output (/Ceil_output_0) does not exist in the graph"). Read from the model itself:
/// ModelProto graph (7) -> GraphProto node (1) -> NodeProto output (2), op_type (4). None: no Ceil step.
pub fn ceil_output_name(model: &[u8]) -> Option<String> {
    // Protobuf: (key varint, value) pairs; wire type 0 varint, 1 eight bytes, 2 length and bytes, 5 four bytes.
    fn varint(b: &[u8], at: &mut usize) -> Option<u64> {
        let mut v = 0u64;
        for shift in (0..64).step_by(7) {
            let byte = *b.get(*at)?;
            *at += 1;
            v |= ((byte & 0x7f) as u64) << shift;
            if byte & 0x80 == 0 { return Some(v); }
        }
        None
    }
    // Each (field number, bytes) of a message's length-delimited fields.
    fn fields(b: &[u8]) -> Vec<(u64, &[u8])> {
        let mut out = Vec::new();
        let mut at = 0;
        while at < b.len() {
            let Some(key) = varint(b, &mut at) else { break };
            match key & 7 {
                0 => { if varint(b, &mut at).is_none() { break; } }
                1 => at += 8,
                5 => at += 4,
                2 => {
                    let Some(len) = varint(b, &mut at) else { break };
                    let end = at.saturating_add(len as usize);
                    if end > b.len() { break; }
                    out.push((key >> 3, &b[at..end]));
                    at = end;
                }
                _ => break,
            }
        }
        out
    }
    for (_, graph) in fields(model).into_iter().filter(|f| f.0 == 7) {
        for (_, node) in fields(graph).into_iter().filter(|f| f.0 == 1) {
            let node = fields(node);
            if node.iter().any(|&(n, v)| n == 4 && v == b"Ceil") {
                if let Some(&(_, out)) = node.iter().find(|f| f.0 == 2) {
                    return std::str::from_utf8(out).ok().map(str::to_string);
                }
            }
        }
    }
    None
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn ceil_output_found_and_added() {
        // A ModelProto: ir_version (1, varint), graph (7) { node (1) { input (1) "x", output (2) "w_ceil",
        // op_type (4) "Ceil" }, an initializer-like field (5) skipped }.
        let s = |key: u8, body: &[u8]| [&[key, body.len() as u8][..], body].concat();
        let node = [s(0x0a, b"x"), s(0x12, b"w_ceil"), s(0x22, b"Ceil")].concat();
        let other = [s(0x12, b"y"), s(0x22, b"Exp")].concat();
        let graph = [s(0x0a, &other), s(0x2a, &[1, 2, 3]), s(0x0a, &node)].concat();
        let model = [&[0x08, 8][..], &s(0x3a, &graph)].concat();
        assert_eq!(ceil_output_name(&model).as_deref(), Some("w_ceil"));
        // With the output added, the model still parses and has it.
        let added = with_ceil_output(model.clone(), "w_ceil");
        assert_eq!(ceil_output_name(&added).as_deref(), Some("w_ceil"));
        assert!(added.ends_with(b"w_ceil"));
        assert_eq!(ceil_output_name(&[0x08, 8]), None);
        assert_eq!(ceil_output_name(&[0x3a, 200, 1]), None); // cut short: none, no panic
    }
}
