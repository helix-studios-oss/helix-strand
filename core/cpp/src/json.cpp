// Strand for C++: JSON reading and writing.
#include "strand/json.hpp"

#include <cmath>
#include <cstdio>
#include <cstdlib>

namespace strand {

namespace {

const Json::Array kNoItems;
const Json::Members kNoMembers;
const std::string kNoString;
const Json kJsonNull;

[[noreturn]] void jsonFail(std::string_view text, std::size_t pos, const char* what) {
    int line = 1, column = 1;
    for (std::size_t i = 0; i < pos && i < text.size(); i++) {
        if (text[i] == '\n') {
            line++;
            column = 1;
        } else {
            column++;
        }
    }
    throw JsonError(std::string("JSON: ") + what + " at line " + std::to_string(line) + ", column " + std::to_string(column));
}

void appendUtf8(std::string& out, unsigned long cp) {
    if (cp < 0x80) {
        out += static_cast<char>(cp);
    } else if (cp < 0x800) {
        out += static_cast<char>(0xC0 | (cp >> 6));
        out += static_cast<char>(0x80 | (cp & 0x3F));
    } else if (cp < 0x10000) {
        out += static_cast<char>(0xE0 | (cp >> 12));
        out += static_cast<char>(0x80 | ((cp >> 6) & 0x3F));
        out += static_cast<char>(0x80 | (cp & 0x3F));
    } else {
        out += static_cast<char>(0xF0 | (cp >> 18));
        out += static_cast<char>(0x80 | ((cp >> 12) & 0x3F));
        out += static_cast<char>(0x80 | ((cp >> 6) & 0x3F));
        out += static_cast<char>(0x80 | (cp & 0x3F));
    }
}

int hexDigit(char c) {
    if (c >= '0' && c <= '9') return c - '0';
    if (c >= 'a' && c <= 'f') return c - 'a' + 10;
    if (c >= 'A' && c <= 'F') return c - 'A' + 10;
    return -1;
}

class JsonReader {
public:
    explicit JsonReader(std::string_view text) : text_(text) {}

    Json readDocument() {
        Json v = readValue(0);
        skipSpace();
        if (pos_ < text_.size()) jsonFail(text_, pos_, "trailing characters");
        return v;
    }

private:
    std::string_view text_;
    std::size_t pos_ = 0;

    void skipSpace() {
        while (pos_ < text_.size()) {
            char c = text_[pos_];
            if (c != ' ' && c != '\t' && c != '\r' && c != '\n') break;
            pos_++;
        }
    }

    bool startsWith(std::string_view word) const { return text_.substr(pos_, word.size()) == word; }

    Json readValue(int depth) {
        if (depth > 512) jsonFail(text_, pos_, "too deep");
        skipSpace();
        if (pos_ >= text_.size()) jsonFail(text_, pos_, "unexpected end");
        char c = text_[pos_];
        if (c == '{') return readObject(depth);
        if (c == '[') return readArray(depth);
        if (c == '"') return Json(readString());
        if (startsWith("true")) {
            pos_ += 4;
            return Json(true);
        }
        if (startsWith("false")) {
            pos_ += 5;
            return Json(false);
        }
        if (startsWith("null")) {
            pos_ += 4;
            return Json();
        }
        return readNumber();
    }

    Json readObject(int depth) {
        Json o = Json::object();
        pos_++;
        skipSpace();
        if (pos_ < text_.size() && text_[pos_] == '}') {
            pos_++;
            return o;
        }
        for (;;) {
            skipSpace();
            if (pos_ >= text_.size() || text_[pos_] != '"') jsonFail(text_, pos_, "expected a key");
            std::string key = readString();
            skipSpace();
            if (pos_ >= text_.size() || text_[pos_] != ':') jsonFail(text_, pos_, "expected ':'");
            pos_++;
            Json v = readValue(depth + 1);
            o.set(std::move(key), std::move(v));
            skipSpace();
            if (pos_ < text_.size() && text_[pos_] == '}') {
                pos_++;
                return o;
            }
            if (pos_ >= text_.size() || text_[pos_] != ',') jsonFail(text_, pos_, "expected ',' or '}'");
            pos_++;
        }
    }

    Json readArray(int depth) {
        Json a = Json::array();
        pos_++;
        skipSpace();
        if (pos_ < text_.size() && text_[pos_] == ']') {
            pos_++;
            return a;
        }
        for (;;) {
            a.push(readValue(depth + 1));
            skipSpace();
            if (pos_ < text_.size() && text_[pos_] == ']') {
                pos_++;
                return a;
            }
            if (pos_ >= text_.size() || text_[pos_] != ',') jsonFail(text_, pos_, "expected ',' or ']'");
            pos_++;
        }
    }

    std::string readString() {
        std::size_t start = pos_;
        pos_++;
        std::string out;
        for (;;) {
            if (pos_ >= text_.size()) jsonFail(text_, start, "unclosed string");
            char c = text_[pos_];
            if (c == '"') {
                pos_++;
                return out;
            }
            if (c != '\\') {
                out += c;
                pos_++;
                continue;
            }
            if (pos_ + 1 >= text_.size()) jsonFail(text_, pos_, "bad escape");
            char e = text_[pos_ + 1];
            switch (e) {
            case '"': out += '"'; break;
            case '\\': out += '\\'; break;
            case '/': out += '/'; break;
            case 'b': out += '\b'; break;
            case 'f': out += '\f'; break;
            case 'n': out += '\n'; break;
            case 'r': out += '\r'; break;
            case 't': out += '\t'; break;
            case 'u': {
                unsigned long cp = readHex4(pos_ + 2);
                pos_ += 6;
                if (cp >= 0xD800 && cp <= 0xDBFF && text_.substr(pos_, 2) == "\\u") {
                    unsigned long lo = 0;
                    bool okLow = true;
                    for (std::size_t i = 0; i < 4; i++) {
                        int d = pos_ + 2 + i < text_.size() ? hexDigit(text_[pos_ + 2 + i]) : -1;
                        if (d < 0) okLow = false;
                        else lo = lo * 16 + static_cast<unsigned long>(d);
                    }
                    if (okLow && lo >= 0xDC00 && lo <= 0xDFFF) {
                        cp = 0x10000 + (cp - 0xD800) * 0x400 + (lo - 0xDC00);
                        pos_ += 6;
                    }
                }
                appendUtf8(out, cp);
                continue;
            }
            default: jsonFail(text_, pos_, "bad escape");
            }
            pos_ += 2;
        }
    }

    unsigned long readHex4(std::size_t at) {
        unsigned long cp = 0;
        for (std::size_t i = 0; i < 4; i++) {
            int d = at + i < text_.size() ? hexDigit(text_[at + i]) : -1;
            if (d < 0) jsonFail(text_, pos_, "bad unicode escape");
            cp = cp * 16 + static_cast<unsigned long>(d);
        }
        return cp;
    }

    Json readNumber() {
        std::size_t start = pos_;
        std::size_t i = pos_;
        auto digits = [&]() {
            std::size_t from = i;
            while (i < text_.size() && text_[i] >= '0' && text_[i] <= '9') i++;
            return i > from;
        };
        if (i < text_.size() && text_[i] == '-') i++;
        if (!digits()) jsonFail(text_, start, "unexpected character");
        if (i < text_.size() && text_[i] == '.') {
            i++;
            digits();
        }
        if (i < text_.size() && (text_[i] == 'e' || text_[i] == 'E')) {
            i++;
            if (i < text_.size() && (text_[i] == '+' || text_[i] == '-')) i++;
            if (!digits()) jsonFail(text_, start, "bad number");
        }
        std::string number(text_.substr(start, i - start));
        char* end = nullptr;
        double value = std::strtod(number.c_str(), &end);
        if (end == nullptr || *end != '\0') jsonFail(text_, start, "bad number");
        pos_ = i;
        return Json(value);
    }
};

void dumpInto(std::string& out, const Json& v, int indent, int level);

void newline(std::string& out, int indent, int level) {
    if (indent < 0) return;
    out += '\n';
    out.append(static_cast<std::size_t>(indent * level), ' ');
}

void dumpInto(std::string& out, const Json& v, int indent, int level) {
    switch (v.type()) {
    case Json::Type::Null: out += "null"; return;
    case Json::Type::Bool: out += v.asBool() ? "true" : "false"; return;
    case Json::Type::Number: out += jsonNumber(v.asNumber()); return;
    case Json::Type::String: out += jsonString(v.asString()); return;
    case Json::Type::Array: {
        const auto& items = v.items();
        if (items.empty()) {
            out += "[]";
            return;
        }
        out += '[';
        for (std::size_t i = 0; i < items.size(); i++) {
            newline(out, indent, level + 1);
            dumpInto(out, items[i], indent, level + 1);
            if (i + 1 < items.size()) out += ',';
        }
        newline(out, indent, level);
        out += ']';
        return;
    }
    case Json::Type::Object: {
        const auto& members = v.members();
        if (members.empty()) {
            out += "{}";
            return;
        }
        out += '{';
        for (std::size_t i = 0; i < members.size(); i++) {
            newline(out, indent, level + 1);
            out += jsonString(members[i].first);
            out += indent >= 0 ? ": " : ":";
            dumpInto(out, members[i].second, indent, level + 1);
            if (i + 1 < members.size()) out += ',';
        }
        newline(out, indent, level);
        out += '}';
        return;
    }
    }
}

} // namespace

Json Json::array(Array items) {
    Json j;
    j.type_ = Type::Array;
    j.array_ = std::make_shared<Array>(std::move(items));
    return j;
}

Json Json::object(Members members) {
    Json j;
    j.type_ = Type::Object;
    j.members_ = std::make_shared<Members>();
    for (auto& m : members) j.set(std::move(m.first), std::move(m.second));
    return j;
}

Json Json::parse(std::string_view text) {
    JsonReader reader(text);
    return reader.readDocument();
}

std::string Json::dump(int indent) const {
    std::string out;
    dumpInto(out, *this, indent, 0);
    return out;
}

bool Json::asBool() const { return type_ == Type::Bool && bool_; }
double Json::asNumber() const { return type_ == Type::Number ? number_ : 0; }
const std::string& Json::asString() const { return type_ == Type::String ? *string_ : kNoString; }
const Json::Array& Json::items() const { return type_ == Type::Array ? *array_ : kNoItems; }
const Json::Members& Json::members() const { return type_ == Type::Object ? *members_ : kNoMembers; }

void Json::own() {
    if (type_ == Type::Array && array_.use_count() > 1) array_ = std::make_shared<Array>(*array_);
    if (type_ == Type::Object && members_.use_count() > 1) members_ = std::make_shared<Members>(*members_);
}

Json::Array& Json::items() {
    if (type_ != Type::Array) throw std::logic_error("JSON: not an array");
    own();
    return *array_;
}

Json::Members& Json::members() {
    if (type_ != Type::Object) throw std::logic_error("JSON: not an object");
    own();
    return *members_;
}

const Json* Json::find(std::string_view key) const {
    if (type_ != Type::Object) return nullptr;
    for (const auto& m : *members_)
        if (m.first == key) return &m.second;
    return nullptr;
}

Json* Json::find(std::string_view key) {
    if (type_ != Type::Object) return nullptr;
    own();
    for (auto& m : *members_)
        if (m.first == key) return &m.second;
    return nullptr;
}

void Json::set(std::string key, Json value) {
    if (type_ != Type::Object) throw std::logic_error("JSON: not an object");
    own();
    for (auto& m : *members_) {
        if (m.first == key) {
            m.second = std::move(value);
            return;
        }
    }
    members_->emplace_back(std::move(key), std::move(value));
}

bool Json::remove(std::string_view key) {
    if (type_ != Type::Object) return false;
    own();
    for (auto it = members_->begin(); it != members_->end(); ++it) {
        if (it->first == key) {
            members_->erase(it);
            return true;
        }
    }
    return false;
}

void Json::push(Json value) {
    if (type_ != Type::Array) throw std::logic_error("JSON: not an array");
    own();
    array_->push_back(std::move(value));
}

std::size_t Json::size() const {
    if (type_ == Type::Array) return array_->size();
    if (type_ == Type::Object) return members_->size();
    return 0;
}

const Json& Json::operator[](std::size_t i) const {
    if (type_ != Type::Array || i >= array_->size()) return kJsonNull;
    return (*array_)[i];
}

bool Json::equals(const Json& other) const {
    if (type_ != other.type_) return false;
    switch (type_) {
    case Type::Null: return true;
    case Type::Bool: return bool_ == other.bool_;
    case Type::Number: return number_ == other.number_;
    case Type::String: return *string_ == *other.string_;
    case Type::Array: {
        const auto& a = *array_;
        const auto& b = *other.array_;
        if (a.size() != b.size()) return false;
        for (std::size_t i = 0; i < a.size(); i++)
            if (!a[i].equals(b[i])) return false;
        return true;
    }
    case Type::Object: {
        if (members_->size() != other.members_->size()) return false;
        for (const auto& m : *members_) {
            const Json* o = other.find(m.first);
            if (o == nullptr || !m.second.equals(*o)) return false;
        }
        return true;
    }
    }
    return false;
}

std::string jsonNumber(double n) {
    if (std::isnan(n) || std::isinf(n)) return "null";
    char buffer[40];
    if (n == std::floor(n) && std::fabs(n) < 1e15) {
        std::snprintf(buffer, sizeof buffer, "%.0f", n);
        std::string s(buffer);
        return s == "-0" ? "0" : s;
    }
    for (int p = 1; p <= 17; p++) {
        std::snprintf(buffer, sizeof buffer, "%.*g", p, n);
        if (std::strtod(buffer, nullptr) == n) return buffer;
    }
    std::snprintf(buffer, sizeof buffer, "%.17g", n);
    return buffer;
}

std::string jsonString(std::string_view s) {
    std::string out;
    out.reserve(s.size() + 2);
    out += '"';
    for (char ch : s) {
        auto c = static_cast<unsigned char>(ch);
        switch (c) {
        case '"': out += "\\\""; break;
        case '\\': out += "\\\\"; break;
        case '\n': out += "\\n"; break;
        case '\r': out += "\\r"; break;
        case '\t': out += "\\t"; break;
        case '\b': out += "\\b"; break;
        case '\f': out += "\\f"; break;
        default:
            if (c < 0x20 || c == 0x7F) {
                char buffer[8];
                std::snprintf(buffer, sizeof buffer, "\\u%04x", c);
                out += buffer;
            } else {
                out += ch;
            }
        }
    }
    out += '"';
    return out;
}

} // namespace strand
