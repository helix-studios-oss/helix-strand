// Strand for C++: runtime values.
#include "strand/value.hpp"

#include <cmath>
#include <cstdio>
#include <cstdlib>

namespace strand {

namespace {
const std::string kEmptyText;
const std::vector<double> kNoComponents;
const std::vector<Value> kNoValues;
const Reference kNoReference;
} // namespace

Value Value::vector(std::vector<double> components) {
    Value v;
    v.kind_ = Kind::Vector;
    v.vector_ = std::make_shared<const std::vector<double>>(std::move(components));
    return v;
}

Value Value::list(std::vector<Value> items) {
    Value v;
    v.kind_ = Kind::List;
    v.list_ = std::make_shared<const std::vector<Value>>(std::move(items));
    return v;
}

Value Value::reference(std::string kind, std::string path) {
    Value v;
    v.kind_ = Kind::Reference;
    v.reference_ = std::make_shared<const Reference>(Reference{std::move(kind), std::move(path)});
    return v;
}

const std::string& Value::text() const { return kind_ == Kind::Text ? *text_ : kEmptyText; }
const std::vector<double>& Value::components() const { return kind_ == Kind::Vector ? *vector_ : kNoComponents; }
const std::vector<Value>& Value::items() const { return kind_ == Kind::List ? *list_ : kNoValues; }
const Reference& Value::reference() const { return kind_ == Kind::Reference ? *reference_ : kNoReference; }

std::string Value::typeName() const {
    switch (kind_) {
    case Kind::Null: return "null";
    case Kind::Number: return "number";
    case Kind::Bool: return "bool";
    case Kind::Text: return "string";
    case Kind::Vector: return "vector" + std::to_string(vector_->size());
    case Kind::List: return "list";
    case Kind::Reference: return "reference";
    }
    return "null";
}

std::string Value::toText() const {
    switch (kind_) {
    case Kind::Null: return "null";
    case Kind::Number: return formatNumber(number_);
    case Kind::Bool: return bool_ ? "true" : "false";
    case Kind::Text: return *text_;
    case Kind::Vector: {
        std::string s = "(";
        for (std::size_t i = 0; i < vector_->size(); i++) {
            if (i > 0) s += ", ";
            s += formatNumber((*vector_)[i]);
        }
        return s + ")";
    }
    case Kind::List: {
        std::string s = "(";
        for (std::size_t i = 0; i < list_->size(); i++) {
            if (i > 0) s += ", ";
            s += (*list_)[i].toText();
        }
        return s + ")";
    }
    case Kind::Reference: return reference_->kind + ":" + reference_->path;
    }
    return "null";
}

bool Value::equals(const Value& other) const {
    // A vector and a list never compare equal, as in the other cores.
    if (kind_ != other.kind_) return false;
    switch (kind_) {
    case Kind::Null: return true;
    case Kind::Number: return number_ == other.number_;
    case Kind::Bool: return bool_ == other.bool_;
    case Kind::Text: return *text_ == *other.text_;
    case Kind::Vector: return *vector_ == *other.vector_;
    case Kind::List: {
        if (list_->size() != other.list_->size()) return false;
        for (std::size_t i = 0; i < list_->size(); i++)
            if (!(*list_)[i].equals((*other.list_)[i])) return false;
        return true;
    }
    case Kind::Reference: return reference_->kind == other.reference_->kind && reference_->path == other.reference_->path;
    }
    return false;
}

std::optional<Value> Value::referenceFromJson(const Json& j) {
    if (!j.isObject() || j.size() != 1) return std::nullopt;
    const auto& m = j.members()[0];
    if ((m.first == "asset" || m.first == "object") && m.second.isString()) return Value::reference(m.first, m.second.asString());
    return std::nullopt;
}

std::optional<Value> Value::fromJson(const Json& j) {
    switch (j.type()) {
    case Json::Type::Null: return Value();
    case Json::Type::Bool: return Value(j.asBool());
    case Json::Type::Number: return Value(j.asNumber());
    case Json::Type::String: return Value(j.asString());
    case Json::Type::Array: {
        bool allNumbers = true;
        for (const auto& item : j.items())
            if (!item.isNumber()) {
                allNumbers = false;
                break;
            }
        if (allNumbers) {
            std::vector<double> c;
            c.reserve(j.size());
            for (const auto& item : j.items()) c.push_back(item.asNumber());
            return Value::vector(std::move(c));
        }
        std::vector<Value> items;
        items.reserve(j.size());
        for (const auto& item : j.items()) {
            auto v = fromJson(item);
            if (!v) return std::nullopt;
            items.push_back(std::move(*v));
        }
        return Value::list(std::move(items));
    }
    case Json::Type::Object: return referenceFromJson(j);
    }
    return std::nullopt;
}

Json Value::toJson() const {
    switch (kind_) {
    case Kind::Null: return Json();
    case Kind::Number: return Json(number_);
    case Kind::Bool: return Json(bool_);
    case Kind::Text: return Json(*text_);
    case Kind::Vector: {
        Json a = Json::array();
        for (double c : *vector_) a.push(Json(c));
        return a;
    }
    case Kind::List: {
        Json a = Json::array();
        for (const auto& item : *list_) a.push(item.toJson());
        return a;
    }
    case Kind::Reference: return Json::object({{reference_->kind, Json(reference_->path)}});
    }
    return Json();
}

std::string formatNumber(double x) {
    if (std::isnan(x)) return "NaN";
    if (std::isinf(x)) return x > 0 ? "Infinity" : "-Infinity";
    if (x == 0) return "0";
    std::string sign;
    if (x < 0) {
        sign = "-";
        x = -x;
    }
    // The shortest digits that read back as x: x = 0.digits × 10^n.
    std::string digits;
    int n = 0;
    char buffer[64];
    for (int p = 1; p <= 17; p++) {
        std::snprintf(buffer, sizeof buffer, "%.*e", p - 1, x);
        if (std::strtod(buffer, nullptr) == x || p == 17) {
            std::string s(buffer);
            auto e = s.find('e');
            std::string mantissa = s.substr(0, e);
            int exponent = std::atoi(s.c_str() + e + 1);
            for (char c : mantissa)
                if (c != '.') digits += c;
            while (digits.size() > 1 && digits.back() == '0') digits.pop_back();
            n = exponent + 1;
            break;
        }
    }
    int k = static_cast<int>(digits.size());
    if (k <= n && n <= 21) return sign + digits + std::string(static_cast<std::size_t>(n - k), '0');
    if (0 < n && n <= 21) return sign + digits.substr(0, static_cast<std::size_t>(n)) + "." + digits.substr(static_cast<std::size_t>(n));
    if (-6 < n && n <= 0) return sign + "0." + std::string(static_cast<std::size_t>(-n), '0') + digits;
    int e = n - 1;
    std::string s = sign + digits.substr(0, 1);
    if (k > 1) s += "." + digits.substr(1);
    return s + "e" + (e < 0 ? "-" : "+") + std::to_string(e < 0 ? -e : e);
}

bool isColor(std::string_view text) {
    if (text.size() != 7 && text.size() != 9) return false;
    if (text[0] != '#') return false;
    for (std::size_t i = 1; i < text.size(); i++) {
        char c = text[i];
        bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        if (!hex) return false;
    }
    return true;
}

std::optional<Color> parseColor(std::string_view text) {
    if (!isColor(text)) return std::nullopt;
    auto hex = [&](std::size_t i) {
        return static_cast<double>(std::strtol(std::string(text.substr(i, 2)).c_str(), nullptr, 16)) / 255.0;
    };
    Color c;
    c.r = hex(1);
    c.g = hex(3);
    c.b = hex(5);
    c.a = text.size() == 9 ? hex(7) : 1.0;
    return c;
}

} // namespace strand
