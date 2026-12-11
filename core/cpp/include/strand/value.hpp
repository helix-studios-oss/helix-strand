// Strand for C++: runtime values (format §3, execution §12-13) and engine objects.
//
//   null       Value()
//   number     Value(1.5)
//   bool       Value(true)
//   text       Value("hello")
//   vector     Value::vector({1, 2, 3}): numbers only
//   list       Value::list({...}): any values
//   reference  Value::reference("object" | "asset", path)
//
// Values are immutable and cheap to copy (vectors, lists and references are shared).
#pragma once

#include <memory>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "strand/json.hpp"

namespace strand {

// An engine object as the runtime sees it: an opaque pointer (an actor, a node…) or, for tests and
// tools, a name. Two objects are the same when both their pointer and their name are.
class Object {
public:
    Object() = default;
    explicit Object(const void* pointer) : pointer_(pointer) {}
    static Object named(std::string name) {
        Object o;
        o.name_ = std::move(name);
        return o;
    }

    const void* pointer() const { return pointer_; }
    template <typename T> T* as() const { return static_cast<T*>(const_cast<void*>(pointer_)); }
    const std::string& name() const { return name_; }
    bool empty() const { return pointer_ == nullptr && name_.empty(); }
    explicit operator bool() const { return !empty(); }

    bool operator==(const Object& o) const { return pointer_ == o.pointer_ && name_ == o.name_; }
    bool operator!=(const Object& o) const { return !(*this == o); }
    bool operator<(const Object& o) const {
        if (pointer_ != o.pointer_) return pointer_ < o.pointer_;
        return name_ < o.name_;
    }

private:
    const void* pointer_ = nullptr;
    std::string name_;
};

struct Reference {
    std::string kind; // "object" or "asset"
    std::string path;
};

class Value {
public:
    enum class Kind { Null, Number, Bool, Text, Vector, List, Reference };

    Value() = default;
    Value(std::nullptr_t) {}
    Value(double n) : kind_(Kind::Number), number_(n) {}
    Value(int n) : kind_(Kind::Number), number_(n) {}
    Value(bool b) : kind_(Kind::Bool), bool_(b) {}
    Value(const char* s) : kind_(Kind::Text), text_(std::make_shared<const std::string>(s)) {}
    Value(std::string s) : kind_(Kind::Text), text_(std::make_shared<const std::string>(std::move(s))) {}
    Value(std::string_view s) : kind_(Kind::Text), text_(std::make_shared<const std::string>(s)) {}

    static Value vector(std::vector<double> components);
    static Value list(std::vector<Value> items);
    static Value reference(std::string kind, std::string path);

    Kind kind() const { return kind_; }
    bool isNull() const { return kind_ == Kind::Null; }
    bool isNumber() const { return kind_ == Kind::Number; }
    bool isBool() const { return kind_ == Kind::Bool; }
    bool isText() const { return kind_ == Kind::Text; }
    bool isVector() const { return kind_ == Kind::Vector; }
    bool isList() const { return kind_ == Kind::List; }
    bool isReference() const { return kind_ == Kind::Reference; }

    double number() const { return kind_ == Kind::Number ? number_ : 0; }
    bool boolean() const { return kind_ == Kind::Bool && bool_; }
    const std::string& text() const;
    const std::vector<double>& components() const;
    const std::vector<Value>& items() const;
    const Reference& reference() const;

    // The type used by strict variables (execution §13): null, number, bool, string, vectorN,
    // list, reference.
    std::string typeName() const;
    // Text conversion (execution §12): numbers as in ECMAScript, lists as (a, b).
    std::string toText() const;
    // Equality by content: same kind and same contents.
    bool equals(const Value& other) const;
    bool operator==(const Value& other) const { return equals(other); }
    bool operator!=(const Value& other) const { return !equals(other); }

    // A JSON literal as a value, or nothing when the JSON is not a value literal.
    static std::optional<Value> fromJson(const Json& j);
    // A reference literal: an object with one key, asset or object, whose value is a string.
    static std::optional<Value> referenceFromJson(const Json& j);
    Json toJson() const;

private:
    Kind kind_ = Kind::Null;
    double number_ = 0;
    bool bool_ = false;
    std::shared_ptr<const std::string> text_;
    std::shared_ptr<const std::vector<double>> vector_;
    std::shared_ptr<const std::vector<Value>> list_;
    std::shared_ptr<const Reference> reference_;
};

// Number text as ECMAScript Number::toString, so every engine prints 1, 0.5 and 1e+21.
std::string formatNumber(double x);

// True for #RRGGBB or #RRGGBBAA.
bool isColor(std::string_view text);

struct Color {
    double r = 0, g = 0, b = 0, a = 1;
};
// Red, green, blue and alpha in 0..1, or nothing for text that is not a color.
std::optional<Color> parseColor(std::string_view text);

} // namespace strand
