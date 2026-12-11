// Strand for C++: JSON reading and writing. Objects keep their key order, so documents and
// catalogs round-trip unchanged. Numbers are doubles.
#pragma once

#include <cstddef>
#include <memory>
#include <stdexcept>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

namespace strand {

class Json;

// An error while reading JSON text, with its line and column.
class JsonError : public std::runtime_error {
public:
    explicit JsonError(const std::string& message) : std::runtime_error(message) {}
};

class Json {
public:
    enum class Type { Null, Bool, Number, String, Array, Object };
    using Array = std::vector<Json>;
    using Member = std::pair<std::string, Json>;
    using Members = std::vector<Member>;

    Json() = default;
    Json(std::nullptr_t) {}
    Json(bool b) : type_(Type::Bool), bool_(b) {}
    Json(double n) : type_(Type::Number), number_(n) {}
    Json(int n) : type_(Type::Number), number_(n) {}
    Json(long long n) : type_(Type::Number), number_(static_cast<double>(n)) {}
    Json(const char* s) : type_(Type::String), string_(std::make_shared<std::string>(s)) {}
    Json(std::string s) : type_(Type::String), string_(std::make_shared<std::string>(std::move(s))) {}
    Json(std::string_view s) : type_(Type::String), string_(std::make_shared<std::string>(s)) {}

    static Json array(Array items = {});
    static Json object(Members members = {});

    // Parses JSON text. Throws JsonError with a line and column on bad input.
    static Json parse(std::string_view text);

    // Writes JSON: compact, or pretty with this many spaces per level.
    std::string dump(int indent = -1) const;

    Type type() const { return type_; }
    bool isNull() const { return type_ == Type::Null; }
    bool isBool() const { return type_ == Type::Bool; }
    bool isNumber() const { return type_ == Type::Number; }
    bool isString() const { return type_ == Type::String; }
    bool isArray() const { return type_ == Type::Array; }
    bool isObject() const { return type_ == Type::Object; }

    bool asBool() const;
    double asNumber() const;
    const std::string& asString() const;
    const Array& items() const;
    const Members& members() const;
    Array& items();
    Members& members();

    // Object access. find gives nullptr for a missing key (or when this is not an object).
    const Json* find(std::string_view key) const;
    Json* find(std::string_view key);
    // Sets a key, keeping the key order (new keys go last).
    void set(std::string key, Json value);
    bool remove(std::string_view key);
    // Array access.
    void push(Json value);
    std::size_t size() const;
    const Json& operator[](std::size_t i) const;

    // Deep equality: numbers by value, objects by keys (any order), arrays by order.
    bool equals(const Json& other) const;

private:
    Type type_ = Type::Null;
    bool bool_ = false;
    double number_ = 0;
    // Strings, arrays and objects are shared and copied on write, so copies are cheap.
    std::shared_ptr<std::string> string_;
    std::shared_ptr<Array> array_;
    std::shared_ptr<Members> members_;
    void own();
};

// Number text used by dump: integers without a fraction, other numbers with the shortest
// round-trip digits.
std::string jsonNumber(double n);
// A JSON string literal (quotes included).
std::string jsonString(std::string_view s);

} // namespace strand
