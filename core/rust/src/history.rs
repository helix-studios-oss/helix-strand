//! Undo and redo of whole documents. Typing in one field within a short time is one step.

use std::time::Duration;

pub const LIMIT: usize = 200;
pub const MERGE: Duration = Duration::from_millis(1200);

#[derive(Debug, Clone)]
pub struct History<T> {
    pub present: T,
    pub past: Vec<T>,
    pub future: Vec<T>,
    /// Key and time of the last commit, to merge quick edits of the same field.
    key: Option<String>,
    time: Option<Duration>,
}

impl<T: Clone + PartialEq> History<T> {
    pub fn new(present: T) -> Self {
        History { present, past: vec![], future: vec![], key: None, time: None }
    }

    fn push_past(&mut self, old: T) {
        self.past.push(old);
        if self.past.len() > LIMIT {
            self.past.remove(0);
        }
    }

    /// Makes `next` the present. With a key equal to the last commit's, within [`MERGE`] of it (`now` is any
    /// monotonic clock), the two are one undo step.
    pub fn commit(&mut self, next: T, key: Option<&str>, now: Duration) {
        if next == self.present {
            return;
        }
        let merge = key.is_some() && key == self.key.as_deref() && self.time.is_some_and(|t| now.saturating_sub(t) < MERGE);
        self.future.clear();
        self.time = Some(now);
        if merge {
            self.present = next;
            return;
        }
        let old = std::mem::replace(&mut self.present, next);
        self.push_past(old);
        self.key = key.map(String::from);
    }

    /// Shows a state without making an undo step (a drag in progress).
    pub fn replace(&mut self, next: T) {
        self.present = next;
    }

    /// One undo step from `before` (shown before a drag started) to `next`.
    pub fn commit_from(&mut self, before: T, next: T, now: Duration) {
        if before == next {
            self.present = next;
            return;
        }
        self.present = next;
        self.push_past(before);
        self.future.clear();
        self.key = None;
        self.time = Some(now);
    }

    pub fn can_undo(&self) -> bool {
        !self.past.is_empty()
    }

    pub fn can_redo(&self) -> bool {
        !self.future.is_empty()
    }

    pub fn undo(&mut self) -> bool {
        let Some(prev) = self.past.pop() else { return false };
        let old = std::mem::replace(&mut self.present, prev);
        self.future.insert(0, old);
        self.key = None;
        self.time = None;
        true
    }

    pub fn redo(&mut self) -> bool {
        if self.future.is_empty() {
            return false;
        }
        let next = self.future.remove(0);
        let old = std::mem::replace(&mut self.present, next);
        self.past.push(old);
        self.key = None;
        self.time = None;
        true
    }
}
